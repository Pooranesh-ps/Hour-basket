using System.Diagnostics;
using System.Net;
using System.Text;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using Microsoft.Win32;
using TimeTrace.Core.Messaging;
using TimeTrace.Database;

namespace TimeTrace.DesktopTests;

/// <summary>The installed browsers with the real extension, browser host and tracker.</summary>
public sealed class BrowserTests : DesktopTest
{
    /// <summary>Plays and pauses with a click, and says so in its title.</summary>
    private const string VideoPage = """
        <title>Video ready</title>
        <body style="margin:0">
        <video src="/video.webm" loop style="width:100vw;height:100vh;background:black" onclick="paused ? play() : pause()"
            ontimeupdate="document.title = `Video playing ${Math.floor(currentTime)}`" onpause="setTimeout(() => document.title = 'Video paused', 500)"></video>
        """;

    [Fact]
    public async Task Edge()
    {
        var program = Find(@"Microsoft\Edge\Application\msedge.exe");
        using var registration = new HostRegistration(@"Software\Microsoft\Edge", "chromium");
        var extension = Path.Combine(Installation.AppFolder, "extensions", "chromium");
        await CheckAsync(
            "msedge",
            url => Task.FromResult(_installation.Start(
                program, [.. ChromiumOptions, $"--disable-extensions-except={extension}", $"--load-extension={extension}", url])),
            url => Task.FromResult(_installation.Start(program, [.. ChromiumOptions, url])));
    }

    // Brave does not read its own key, but Chrome's and Chromium's. The installer sets them all.
    [Theory]
    [InlineData("chrome", @"Google\Chrome\Application\chrome.exe", @"Software\Google\Chrome")]
    [InlineData("brave", @"BraveSoftware\Brave-Browser\Application\brave.exe", @"Software\Google\Chrome")]
    public async Task Chrome_and_Brave(string process, string path, string key)
    {
        var program = Find(path);
        using var registration = new HostRegistration(key, "chromium");
        using var debugger = new ChromiumPipe();
        await CheckAsync(
            process,
            async url =>
            {
                _installation.Start(program, [.. ChromiumOptions, .. debugger.Options, url]);

                // Chrome no longer accepts extensions on its command line.
                await debugger.LoadExtensionAsync(Path.Combine(Installation.AppFolder, "extensions", "chromium"));
            },
            url => Task.FromResult(_installation.Start(program, [.. ChromiumOptions, url])));
    }

    [Theory]
    [InlineData(@"Google\Chrome\Application\chrome.exe")]
    [InlineData(@"Microsoft\Edge\Application\msedge.exe")]
    [InlineData(@"Mozilla Firefox\firefox.exe")]
    public async Task A_playing_video_counts_without_input_and_a_paused_one_does_not(string path)
    {
        using (var database = _installation.OpenDatabase())
        {
            database.SaveSettings(new UserSettings { IdleThreshold = UserSettings.MinIdleThreshold });
        }

        using var site = StartSite(out var port);
        var program = Find(path);
        var url = $"http://127.0.0.1:{port}/video";
        _installation.Start(program, path.Contains("firefox", StringComparison.Ordinal)
            ? ["-no-remote", "-profile", CreateFirefoxProfile(), url]
            : [.. ChromiumOptions, url]);
        var window = await Desktop.WaitForWindowAsync(
            _automation, w => w.Name.StartsWith("Video ready", StringComparison.Ordinal), "the video");
        await Desktop.BringToFrontAsync(window);
        await _installation.StartTrackerAsync();

        var bounds = window.BoundingRectangle;
        var middle = new System.Drawing.Point(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
        Mouse.Click(middle);
        await Installation.WaitForAsync(
            () => Task.FromResult(window.Name.StartsWith("Video playing", StringComparison.Ordinal) ? window : null), "the video to play");
        var wait = UserSettings.MinIdleThreshold + TimeSpan.FromSeconds(8);
        await Task.Delay(wait, TestContext.Current.CancellationToken);
        var playing = await _installation.Client.SendAsync(RequestType.Save);
        Console.WriteLine($"Measured {Path.GetFileName(path)} after {wait.TotalSeconds:0} s of \"{window.Name}\": idle {playing!.IsIdle}");
        Assert.StartsWith("Video playing", window.Name, StringComparison.Ordinal);
        Assert.False(playing.IsIdle);

        Mouse.Click(middle);
        await Installation.WaitForAsync(
            () => Task.FromResult(window.Name.StartsWith("Video paused", StringComparison.Ordinal) ? window : null), "the video to pause");
        await Task.Delay(wait, TestContext.Current.CancellationToken);
        var paused = await _installation.Client.SendAsync(RequestType.Save);
        Console.WriteLine($"Measured {Path.GetFileName(path)} after {wait.TotalSeconds:0} s of \"{window.Name}\": idle {paused!.IsIdle}");
        Assert.True(paused.IsIdle);
    }

    [Fact]
    public async Task Firefox()
    {
        var program = Find(@"Mozilla Firefox\firefox.exe");
        var driver = Path.Combine(Environment.GetEnvironmentVariable("GECKOWEBDRIVER") ?? "", "geckodriver.exe");
        Assert.SkipUnless(File.Exists(driver), "geckodriver is not installed.");
        using var registration = new HostRegistration(@"Software\Mozilla", "firefox");
        using var firefox = new FirefoxDriver();
        await CheckAsync(
            "firefox",
            async url =>
            {
                _installation.Start(driver, "--port", FirefoxDriver.Port);
                await firefox.StartAsync(program, Path.Combine(Installation.AppFolder, "extensions", "firefox"));
                await firefox.OpenAsync(url);
            },
            firefox.OpenAsync);
    }

    private string[] ChromiumOptions =>
    [
        $"--user-data-dir={Path.Combine(_installation.Paths.DataFolder, "profile")}",
        "--no-first-run",
        "--no-default-browser-check",
        "--host-resolver-rules=MAP *.example 127.0.0.1",
    ];

    private async Task CheckAsync(string process, Func<string, Task> openFirst, Func<string, Task> openSecond)
    {
        using var site = StartSite(out var port);
        await _installation.StartTrackerAsync();
        await openFirst($"http://first.example:{port}/private/path");
        var window = await Desktop.WaitForWindowAsync(
            _automation, w => w.Name.Contains("first.example", StringComparison.Ordinal), process);
        await Desktop.BringToFrontAsync(window);
        var status = await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { ConnectedBrowsers.Count: > 0 } s ? s : null,
            "the extension to connect");
        Assert.Equal([process], status.ConnectedBrowsers);

        var clock = Stopwatch.StartNew();
        await Desktop.UseAsync(TimeSpan.FromSeconds(5));
        await openSecond($"http://second.example:{port}/");
        await Installation.WaitForAsync(
            () => Task.FromResult(window.Name.Contains("second.example", StringComparison.Ordinal) ? window : null), "the second page");
        var first = clock.Elapsed;
        clock.Restart();
        await Desktop.UseAsync(TimeSpan.FromSeconds(5));

        // Another app takes over in front of the browser, and the website stops counting.
        var other = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(other);
        var second = clock.Elapsed;
        await Desktop.UseAsync(TimeSpan.FromSeconds(4));
        Console.WriteLine($"Actual {process} {first} and {second}");
        await _installation.Client.SendAsync(RequestType.Save);

        using var database = _installation.OpenDatabase();
        var websites = database.GetWebsites(Everything);
        var totals = database.GetTotals(Everything);
        var apps = database.GetApps(Everything);
        var browser = apps.Single(a => a.App.ProcessName == process).Duration;
        foreach (var entry in database.GetTimeline(Everything))
        {
            Console.WriteLine($"Measured {entry.App.ProcessName} {entry.Start:mm:ss.f} to {entry.End:mm:ss.f}: " +
                string.Join(", ", entry.Websites.Select(w => $"{w.Domain} {w.Start:mm:ss.f} to {w.End:mm:ss.f}")));
        }

        // The extension connects shortly before the test sees it, and starting an app takes a moment.
        AssertClose(first, "first.example");
        AssertClose(second, "second.example");
        void AssertClose(TimeSpan actual, string domain) => Assert.InRange(
            websites.Single(w => w.Domain == domain).Duration.TotalSeconds, actual.TotalSeconds - 1.5, actual.TotalSeconds + 1.5);
        Assert.True(totals.Websites <= browser);
        Assert.Equal(totals.Active, apps.Aggregate(TimeSpan.Zero, (sum, app) => sum + app.Duration));
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public async Task Trace_switches(int round)
    {
        var program = Find(@"Google\Chrome\Application\chrome.exe");
        using var registration = new HostRegistration(@"Software\Google\Chrome", "chromium");
        using var debugger = new ChromiumPipe();
        using var site = StartSite(out var port);
        await _installation.StartTrackerAsync();
        _installation.Start(program, [.. ChromiumOptions, .. debugger.Options, $"http://first.example:{port}/"]);
        await debugger.LoadExtensionAsync(Path.Combine(Installation.AppFolder, "extensions", "chromium"));
        var window = await Desktop.WaitForWindowAsync(_automation, w => w.Name.Contains("first.example", StringComparison.Ordinal), "chrome");
        await Desktop.BringToFrontAsync(window);
        await Installation.WaitForAsync(async () => await _installation.Client.SendAsync(RequestType.Status) is { ConnectedBrowsers.Count: > 0 } s ? s : null, "connect");
        var shown = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            await Task.Delay(i == 0 ? 5000 : 1500, TestContext.Current.CancellationToken);
            var name = $"site{i}.example";
            var asked = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            _installation.Start(program, [.. ChromiumOptions, $"http://{name}:{port}/"]);
            while (!Desktop.FrontTitle.Contains(name, StringComparison.Ordinal)) { await Task.Delay(10); }
            shown.Add($"{name} asked {asked} shown {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
        }

        await Task.Delay(4000, TestContext.Current.CancellationToken);
        foreach (var line in shown) { Console.WriteLine($"TRACE {round} test {line}"); }
        foreach (var file in new[] { "host.log", "tracker.log" })
        {
            using var reader = new StreamReader(new FileStream(Path.Combine(_installation.Paths.DataFolder, file), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            foreach (var line in (await reader.ReadToEndAsync()).Split('\n')) { Console.WriteLine($"TRACE {round} {file} {line.Trim()}"); }
        }
    }

    /// <summary>A profile that skips Firefox's welcome, which would cover the page.</summary>
    private string CreateFirefoxProfile()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_installation.Paths.DataFolder, "profile")).FullName;
        File.WriteAllText(Path.Combine(folder, "user.js"), """
            user_pref("browser.aboutwelcome.enabled", false);
            user_pref("browser.preonboarding.enabled", false);
            user_pref("termsofuse.bypassNotification", true);
            user_pref("datareporting.policy.dataSubmissionPolicyBypassNotification", true);
            user_pref("browser.shell.checkDefaultBrowser", false);
            """);
        return folder;
    }

    internal static string Find(string path)
    {
        var program = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }
            .Select(folder => Path.Combine(Environment.GetFolderPath(folder), path))
            .FirstOrDefault(File.Exists);
        Assert.SkipWhen(program is null, $"{Path.GetFileName(path)} is not installed.");
        return program!;
    }

    internal static HttpListener StartSite(out int port)
    {
        // The browser sends its own host name, so listen on every name. Runners allow this.
        port = Random.Shared.Next(20_000, 40_000);
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://+:{port}/");
        listener.Start();
        _ = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                var context = await listener.GetContextAsync();
                var isVideo = context.Request.Url!.AbsolutePath == "/video.webm";
                context.Response.ContentType = isVideo ? "video/webm" : "text/html";
                await context.Response.OutputStream.WriteAsync(isVideo
                    ? await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "video.webm"))
                    : Encoding.UTF8.GetBytes(context.Request.Url.AbsolutePath == "/video" ? VideoPage : $"<title>{context.Request.Url.Host}</title>"));
                context.Response.Close();
            }
        });
        return listener;
    }

    /// <summary>Registers the browser host for one browser only, which shows that it reads its own key.</summary>
    private sealed class HostRegistration : IDisposable
    {
        private readonly string _key;

        public HostRegistration(string browserKey, string manifest)
        {
            _key = browserKey + @"\NativeMessagingHosts\com.timetrace.host";
            using var key = Registry.CurrentUser.CreateSubKey(_key);
            key.SetValue(null, Path.Combine(Installation.AppFolder, $"native-host-{manifest}.json"));
        }

        public void Dispose() => Registry.CurrentUser.DeleteSubKey(_key, throwOnMissingSubKey: false);
    }
}

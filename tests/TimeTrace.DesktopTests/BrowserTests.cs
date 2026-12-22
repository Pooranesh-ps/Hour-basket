using System.Net;
using System.Text;
using FlaUI.Core.AutomationElements;
using Microsoft.Win32;
using TimeTrace.Core.Messaging;

namespace TimeTrace.DesktopTests;

/// <summary>The installed browsers with the real extension, browser host and tracker.</summary>
public sealed class BrowserTests : DesktopTest
{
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

    // Brave does not read its own key, only one of the others. The installer sets them all.
    [Theory]
    [InlineData("chrome", @"Google\Chrome\Application\chrome.exe", @"Software\Google\Chrome")]
    [InlineData("brave", @"BraveSoftware\Brave-Browser\Application\brave.exe", @"Software\Google\Chrome")]
    [InlineData("brave", @"BraveSoftware\Brave-Browser\Application\brave.exe", @"Software\Chromium")]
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
            _automation, w => w.Name.Contains("Test page", StringComparison.Ordinal), process);
        await Desktop.BringToFrontAsync(window);
        var status = await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { ConnectedBrowsers.Count: > 0 } s ? s : null,
            "the extension to connect");
        Assert.Equal([process], status.ConnectedBrowsers);

        await Desktop.UseAsync(TimeSpan.FromSeconds(5));
        await openSecond($"http://second.example:{port}/");
        await Desktop.UseAsync(TimeSpan.FromSeconds(5));

        // Another app takes over in front of the browser, and the website stops counting.
        var other = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(other);
        await Desktop.UseAsync(TimeSpan.FromSeconds(4));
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

        Assert.InRange(websites.Single(w => w.Domain == "first.example").Duration.TotalSeconds, 4, 9);
        Assert.InRange(websites.Single(w => w.Domain == "second.example").Duration.TotalSeconds, 3, 8);
        Assert.True(totals.Websites <= browser);
        Assert.Equal(totals.Active, apps.Aggregate(TimeSpan.Zero, (sum, app) => sum + app.Duration));
    }

    private static string Find(string path)
    {
        var program = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }
            .Select(folder => Path.Combine(Environment.GetFolderPath(folder), path))
            .FirstOrDefault(File.Exists);
        Assert.SkipWhen(program is null, $"{Path.GetFileName(path)} is not installed.");
        return program!;
    }

    private static HttpListener StartSite(out int port)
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
                context.Response.ContentType = "text/html";
                await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes("<title>Test page</title>"));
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

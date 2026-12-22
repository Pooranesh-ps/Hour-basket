using System.Diagnostics;
using System.Net;
using System.Text;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using Microsoft.Win32;
using TimeTrace.Core;
using TimeTrace.Core.Messaging;
using TimeTrace.Database;

namespace TimeTrace.DesktopTests;

/// <summary>Tracks real windows on a real desktop.</summary>
public sealed class TrackingTests : IDisposable
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(1);

    private readonly Installation _installation = new();
    private readonly UIA3Automation _automation = new();

    public void Dispose()
    {
        _automation.Dispose();
        _installation.Dispose();
    }

    [Fact]
    public async Task Switching_between_real_windows_is_measured_correctly()
    {
        var first = await OpenAsync("charmap.exe");
        var second = await OpenAsync("write.exe", "wordpad", "notepad", "mspaint");
        await Desktop.BringToFrontAsync(first);
        var tracker = await _installation.StartTrackerAsync();

        var clock = Stopwatch.StartNew();
        await Desktop.UseAsync(TimeSpan.FromSeconds(7));
        await Desktop.BringToFrontAsync(second);
        var firstTime = clock.Elapsed;
        clock.Restart();
        await Desktop.UseAsync(TimeSpan.FromSeconds(4));
        await Desktop.BringToFrontAsync(first);
        var secondTime = clock.Elapsed;
        clock.Restart();
        await Desktop.UseAsync(TimeSpan.FromSeconds(3));
        await _installation.Client.SendAsync(RequestType.Save);
        firstTime += clock.Elapsed;

        // A crash straight after a save must lose nothing that was saved.
        tracker.Kill();
        await tracker.WaitForExitAsync(TestContext.Current.CancellationToken);

        using var database = _installation.OpenDatabase();
        var apps = database.GetApps(Everything);
        Console.WriteLine($"Measured {string.Join(", ", apps.Select(a => $"{a.App.DisplayName} {a.Duration}"))}.");
        Console.WriteLine($"Actual {firstTime} and {secondTime}.");

        AssertClose(firstTime, apps.Single(a => a.App.ProcessName.Equals("charmap", StringComparison.OrdinalIgnoreCase)).Duration);
        AssertClose(secondTime, apps.Single(a => !a.App.ProcessName.Equals("charmap", StringComparison.OrdinalIgnoreCase)).Duration);
        AssertNoOverlap(database.GetTimeline(Everything));
    }

    [Fact]
    public async Task Idle_time_is_left_out()
    {
        using (var database = _installation.OpenDatabase())
        {
            database.SaveSettings(new UserSettings { IdleThreshold = UserSettings.MinIdleThreshold });
        }

        var window = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(window);
        var tracker = await _installation.StartTrackerAsync();
        await Desktop.UseAsync(TimeSpan.FromSeconds(4));
        await Task.Delay(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        Assert.True((await _installation.Client.SendAsync(RequestType.Save))!.IsIdle);

        await Desktop.UseAsync(TimeSpan.FromSeconds(4));
        Assert.False((await _installation.Client.SendAsync(RequestType.Save))!.IsIdle);

        using var result = _installation.OpenDatabase();
        var totals = result.GetTotals(Everything);
        Console.WriteLine($"Active {totals.Active}, idle {totals.Idle}.");
        Assert.InRange(totals.Active.TotalSeconds, 6, 9.5);
        Assert.InRange(totals.Idle.TotalSeconds, 18.5, 22);
    }

    [Fact]
    public async Task Pausing_stops_recording_and_a_second_tracker_closes()
    {
        var window = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(window);
        var tracker = await _installation.StartTrackerAsync();

        var second = _installation.Start("TimeTrace.Tracker.exe");
        Assert.True(second.WaitForExit(10_000));

        using var database = _installation.OpenDatabase();
        database.SaveSettings(new UserSettings { IsPaused = true });
        Assert.True((await _installation.Client.SendAsync(RequestType.Reload))!.IsPaused);
        var before = database.GetTotals(Everything).Active;
        await Desktop.UseAsync(TimeSpan.FromSeconds(3));
        await _installation.Client.SendAsync(RequestType.Save);
        Assert.Equal(before, database.GetTotals(Everything).Active);

        await _installation.Client.SendAsync(RequestType.Quit);
        Assert.True(tracker.WaitForExit(10_000));
        Assert.Equal(0, tracker.ExitCode);
    }

    [Fact]
    public async Task Websites_in_Edge_are_tracked_inside_browser_time()
    {
        var edge = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe");
        Assert.SkipUnless(File.Exists(edge), "Edge is not installed.");

        var manifest = Path.Combine(Installation.AppFolder, "native-host-chromium.json");
        const string HostKey = @"Software\Microsoft\Edge\NativeMessagingHosts\com.timetrace.host";
        using (var key = Registry.CurrentUser.CreateSubKey(HostKey))
        {
            key.SetValue(null, manifest);
        }

        using var site = StartSite(out var port);
        var tracker = await _installation.StartTrackerAsync();
        var extension = Path.Combine(Installation.AppFolder, "extensions", "chromium");
        string[] options =
        [
            $"--user-data-dir={Path.Combine(_installation.Paths.DataFolder, "edge")}",
            "--no-first-run",
            "--no-default-browser-check",
            $"--disable-extensions-except={extension}",
            $"--load-extension={extension}",
            "--host-resolver-rules=MAP *.example 127.0.0.1",
        ];
        _installation.Start(edge, [.. options, $"http://first.example:{port}/private/path"]);
        var window = await Desktop.WaitForWindowAsync(_automation, w => w.Name.Contains("Test page", StringComparison.Ordinal), "Edge");
        await Desktop.BringToFrontAsync(window);
        var status = await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { ConnectedBrowsers.Count: > 0 } s ? s : null,
            "the extension to connect");
        Assert.Equal(["msedge"], status.ConnectedBrowsers);

        Console.WriteLine($"Actual connection {DateTimeOffset.UtcNow:mm:ss.f}");
        await Desktop.UseAsync(TimeSpan.FromSeconds(5));
        Console.WriteLine($"Actual second website {DateTimeOffset.UtcNow:mm:ss.f}");
        _installation.Start(edge, [.. options, $"http://second.example:{port}/"]);
        await Desktop.UseAsync(TimeSpan.FromSeconds(5));

        // In front of the browser, another app takes over and the website stops counting.
        var other = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(other);
        await Desktop.UseAsync(TimeSpan.FromSeconds(4));
        await _installation.Client.SendAsync(RequestType.Save);

        using var database = _installation.OpenDatabase();
        var websites = database.GetWebsites(Everything);
        var totals = database.GetTotals(Everything);
        var browser = database.GetApps(Everything).Single(a => a.App.ProcessName == "msedge").Duration;
        foreach (var entry in database.GetTimeline(Everything))
        {
            Console.WriteLine($"Measured {entry.App.ProcessName} {entry.Start:mm:ss.f} to {entry.End:mm:ss.f}: " +
                string.Join(", ", entry.Websites.Select(w => $"{w.Domain} {w.Start:mm:ss.f} to {w.End:mm:ss.f}")));
        }

        Console.WriteLine($"Edge {browser}: {string.Join(", ", websites.Select(w => $"{w.Domain} {w.Duration}"))}. Total {totals.Active}.");

        Assert.InRange(websites.Single(w => w.Domain == "first.example").Duration.TotalSeconds, 4, 9);
        Assert.InRange(websites.Single(w => w.Domain == "second.example").Duration.TotalSeconds, 3, 8);
        Assert.True(totals.Websites <= browser);
        Assert.Equal(
            totals.Active,
            database.GetApps(Everything).Aggregate(TimeSpan.Zero, (sum, app) => sum + app.Duration));
    }

    [Fact]
    public async Task Resource_use_is_low()
    {
        var first = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(first);
        var tracker = await _installation.StartTrackerAsync();
        await Desktop.UseAsync(TimeSpan.FromSeconds(5));

        var active = await MeasureAsync(tracker, () => Desktop.UseAsync(TimeSpan.FromSeconds(30)));
        var report = $"Tracker with a window in use for 30 s: {active}";
        Console.WriteLine(report);
        if (Environment.GetEnvironmentVariable("TIMETRACE_RESULTS") is { } results)
        {
            await File.WriteAllTextAsync(
                Path.Combine(results, "tracker-resources.txt"), report, TestContext.Current.CancellationToken);
        }

        Assert.True(active.CpuPercent < 1, report);
        Assert.True(active.PrivateMegabytes < 100, report);
    }

    private static TimeRange Everything => new(DateTimeOffset.UnixEpoch, DateTimeOffset.UtcNow.AddDays(1));

    private static void AssertClose(TimeSpan expected, TimeSpan actual) =>
        Assert.True((expected - actual).Duration() <= Tolerance, $"Expected {expected} but measured {actual}.");

    private static void AssertNoOverlap(IReadOnlyList<TimelineEntry> timeline) =>
        Assert.All(timeline.Zip(timeline.Skip(1)), pair => Assert.True(pair.First.End <= pair.Second.Start));

    private static async Task<Usage> MeasureAsync(Process process, Func<Task> work)
    {
        process.Refresh();
        var cpu = process.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        await work();
        process.Refresh();
        return new Usage(
            100 * (process.TotalProcessorTime - cpu) / clock.Elapsed / Environment.ProcessorCount,
            process.WorkingSet64 / 1024.0 / 1024,
            process.PrivateMemorySize64 / 1024.0 / 1024,
            process.Threads.Count);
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

    /// <summary>Opens the first of several apps that exists, since Windows versions differ.</summary>
    private async Task<Window> OpenAsync(params string[] names)
    {
        foreach (var name in names)
        {
            try
            {
                var before = _automation.GetDesktop().FindAllChildren()
                    .Select(w => w.Properties.NativeWindowHandle.ValueOrDefault).ToHashSet();
                _installation.Start(name);
                return await Desktop.WaitForWindowAsync(
                    _automation,
                    w => !before.Contains(w.Properties.NativeWindowHandle.Value) && !string.IsNullOrEmpty(w.Name),
                    name);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Not on this version of Windows.
            }
        }

        throw new InvalidOperationException($"None of {string.Join(", ", names)} could be opened.");
    }

    private sealed record Usage(double CpuPercent, double WorkingSetMegabytes, double PrivateMegabytes, int Threads)
    {
        public override string ToString() => FormattableString.Invariant(
            $"CPU {CpuPercent:0.000}% of all cores, working set {WorkingSetMegabytes:0.0} MB, private memory {PrivateMegabytes:0.0} MB, {Threads} threads");
    }
}

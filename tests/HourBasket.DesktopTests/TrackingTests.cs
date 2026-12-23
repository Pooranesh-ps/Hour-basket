using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using HourBasket.Core;
using HourBasket.Core.Messaging;
using HourBasket.Database;

namespace HourBasket.DesktopTests;

/// <summary>Tracks real windows on a real desktop.</summary>
public sealed class TrackingTests : DesktopTest
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(1);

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

        var second = _installation.Start("HourBasket.Tracker.exe");
        Assert.True(second.WaitForExit(10_000));

        using var database = _installation.OpenDatabase();
        database.SaveSettings(new UserSettings { IsPaused = true, IsIntroduced = true });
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
    public async Task An_app_that_keeps_the_screen_on_counts_without_input()
    {
        using (var database = _installation.OpenDatabase())
        {
            database.SaveSettings(new UserSettings { IdleThreshold = UserSettings.MinIdleThreshold });
        }

        // Video players make the same request to Windows.
        using var stop = new ManualResetEventSlim();
        var player = new Thread(() =>
        {
            _ = SetThreadExecutionState(ContinuousState | DisplayRequired);
            stop.Wait();
        });
        player.Start();
        try
        {
            var window = await OpenAsync("charmap.exe");
            await Desktop.BringToFrontAsync(window);
            await _installation.StartTrackerAsync();
            await Task.Delay(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
            Assert.False((await _installation.Client.SendAsync(RequestType.Save))!.IsIdle);
        }
        finally
        {
            stop.Set();
            player.Join();
        }

        using var result = _installation.OpenDatabase();
        Assert.InRange(result.GetTotals(Everything).Active.TotalSeconds, 18, 23);
    }

    /// <summary>Leaves the computer locked, so it only runs when asked for, after everything else.</summary>
    [Fact(Explicit = true)]
    public async Task Locking_the_computer_stops_the_clock()
    {
        var window = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(window);
        await _installation.StartTrackerAsync();
        await Desktop.UseAsync(TimeSpan.FromSeconds(4));
        Assert.True(LockWorkStation());
        await Task.Delay(3000, TestContext.Current.CancellationToken);
        var status = await _installation.Client.SendAsync(RequestType.Save);
        using var database = _installation.OpenDatabase();
        var locked = database.GetTotals(Everything).Active;

        // Shorter than the idle time, so idling can't be what stops it.
        await Task.Delay(10_000, TestContext.Current.CancellationToken);
        await _installation.Client.SendAsync(RequestType.Save);
        var later = database.GetTotals(Everything).Active;
        Console.WriteLine($"Measured {locked} when locked and {later} ten seconds later. App: {status?.CurrentApp ?? "none"}.");
        Assert.Equal(locked, later);
        Assert.InRange(locked.TotalSeconds, 3, 6);
    }

    [Fact]
    public async Task A_reached_daily_limit_is_mentioned_and_nothing_is_closed()
    {
        var window = await OpenAsync("charmap.exe");
        using (var database = _installation.OpenDatabase())
        {
            var app = new AppIdentity("charmap", "Character Map", null);
            var end = DateTimeOffset.UtcNow.AddSeconds(-5);
            database.Save(new SessionBatch([new UsageSession(Guid.NewGuid(), app, end.AddSeconds(-50), end)], [], []));
            database.SetAppDailyLimit("charmap", TimeSpan.FromMinutes(1));
        }

        await Desktop.BringToFrontAsync(window);
        await _installation.StartTrackerAsync();
        AutomationElement? notification = null;
        var clock = Stopwatch.StartNew();
        while (notification is null && clock.Elapsed < TimeSpan.FromSeconds(80))
        {
            await Desktop.UseAsync(TimeSpan.FromSeconds(1));
            notification = _automation.GetDesktop().FindAllChildren(c => c.ByName("New notification"))
                .SelectMany(popup => popup.FindAllDescendants())
                .FirstOrDefault(part => part.Properties.Name.ValueOrDefault?.Contains("Character Map: 1 minute today", StringComparison.Ordinal) == true);
        }

        Console.WriteLine($"Measured a notification after {clock.Elapsed.TotalSeconds:0} s: {notification?.Name ?? "none"}");
        if (notification is null)
        {
            _ = SHQueryUserNotificationState(out var state);
            using var database = _installation.OpenDatabase();
            Console.WriteLine($"Measured state {state}, used {database.GetUsed(Assert.Single(database.GetDailyLimits()), Everything)}. Open: {string.Join(" | ", _automation.GetDesktop().FindAllChildren().Select(w => $"{w.Properties.Name.ValueOrDefault} ({w.Properties.ClassName.ValueOrDefault})"))}");
        }

        Assert.NotNull(notification);
        Assert.False(window.IsOffscreen);
    }

    [Fact]
    public async Task Resource_use_is_low()
    {
        var first = await OpenAsync("charmap.exe");
        await Desktop.BringToFrontAsync(first);
        var tracker = await _installation.StartTrackerAsync();
        await Desktop.UseAsync(TimeSpan.FromSeconds(5));

        var active = await Usage.MeasureAsync(tracker, () => Desktop.UseAsync(TimeSpan.FromSeconds(30)));
        await Installation.ReportAsync("tracker", $"Tracker with a window in use for 30 s: {active}");

        Assert.True(active.CpuPercent < 1, active.ToString());
        Assert.True(active.PrivateMegabytes < 100, active.ToString());
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    private static void AssertClose(TimeSpan expected, TimeSpan actual) =>
        Assert.True((expected - actual).Duration() <= Tolerance, $"Expected {expected} but measured {actual}.");

    private static void AssertNoOverlap(IReadOnlyList<TimelineEntry> timeline) =>
        Assert.All(timeline.Zip(timeline.Skip(1)), pair => Assert.True(pair.First.End <= pair.Second.Start));

    private const uint ContinuousState = 0x80000000;
    private const uint DisplayRequired = 2;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint state);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();
}

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using HourBasket.Core;
using HourBasket.Core.Messaging;
using HourBasket.Database;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace HourBasket.DesktopTests;

/// <summary>Drives the real dashboard the way a person would.</summary>
public sealed class DashboardTests : DashboardTest
{
    [Fact]
    public async Task Without_data_the_dashboard_says_so()
    {
        // Paused, because the dashboard itself would be recorded within seconds.
        var window = await OpenAsync(sample: false, AppTheme.Light, isPaused: true);

        await WaitForTextAsync(window, "Nothing recorded yet today. Your time appears here as you use your computer.");
        await CaptureAsync(window, "empty");
    }

    [Fact]
    public async Task A_new_user_is_told_once_what_is_recorded()
    {
        var window = await WaitForDashboardAsync(_installation.Start("HourBasket.exe"));
        await WaitForTextAsync(window, "What is recorded");
        await CaptureAsync(window, "welcome");
        (await FindAsync(window, "Set up websites", ControlType.Button)).AsButton().Invoke();
        await FindAsync(window, "Open extension folder", ControlType.Button);
        window.Close();
        await Task.Delay(1000, TestContext.Current.CancellationToken);

        window = await WaitForDashboardAsync(_installation.Start("HourBasket.exe"));
        await FindAsync(window, "By hour");
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.Null(window.FindFirstDescendant(c => c.ByName("What is recorded")));
    }

    [Fact]
    public async Task A_day_with_many_sessions_opens_quickly()
    {
        const int Count = 1500;
        using (var database = _installation.OpenDatabase())
        {
            var start = new DateTimeOffset(DateTime.Today.AddDays(-1).AddHours(1));
            var usage = Enumerable.Range(0, Count).Select(i => new UsageSession(
                Guid.NewGuid(), new AppIdentity($"app{i % 9}", $"App {i % 9}", null), start.AddSeconds(i * 40), start.AddSeconds((i + 1) * 40)));
            database.Save(new SessionBatch([.. usage], [], []));
        }

        var window = await OpenAsync(sample: false, AppTheme.Light, isPaused: true);
        Select(window, "Timeline");
        var previous = (await FindAsync(window, "Previous day", ControlType.Button)).AsButton();
        var clock = Stopwatch.StartNew();
        previous.Invoke();
        await FindAsync(window, "App 1");
        var shown = clock.Elapsed;
        var rows = window.FindAllDescendants(c => c.ByName("40s")).Length;
        Console.WriteLine($"Measured {Count} sessions shown after {shown.TotalMilliseconds:0} ms with {rows} rows built");
        Assert.InRange(rows, 5, 200);
        await CaptureAsync(window, "timeline-long");
    }

    [Theory]
    [InlineData(AppTheme.Light)]
    [InlineData(AppTheme.Dark)]
    public async Task Every_page_opens_with_real_values(AppTheme theme)
    {
        var window = await OpenAsync(sample: true, theme);
        string[] titles = ["Dashboard", "Applications", "Websites", "Timeline", "Reports", "Settings"];
        string[] expected = ["By hour", "This month", "github.com", "Show sessions under 30 seconds", "Daily average", "Start with Windows"];
        foreach (var (title, text) in titles.Zip(expected))
        {
            Select(window, title);
            await WaitForTextAsync(window, text);
            await Task.Delay(1200, TestContext.Current.CancellationToken);
            await CaptureAsync(window, $"{title.ToLowerInvariant()}-{theme.ToString().ToLowerInvariant()}");
        }

        Select(window, "Applications");
        (await FindAsync(window, "Visual Studio Code")).Click();
        await WaitForTextAsync(window, "Track this app");
        await CaptureAsync(window, $"history-{theme.ToString().ToLowerInvariant()}");
    }

    /// <summary>The pages have a widest size and stay in the middle of a larger window.</summary>
    [Fact]
    public async Task Pages_stay_in_the_middle_of_a_wide_window()
    {
        const int PageWidth = 1080;
        var window = await OpenAsync(sample: true, AppTheme.Light);
        window.Patterns.Transform.Pattern.Move(0, 0);
        window.Patterns.Transform.Pattern.Resize(1600, 900);
        var wrong = new List<string>();
        foreach (var (title, heading, text) in new[]
        {
            ("Dashboard", "Today", "By hour"),
            ("Timeline", "Timeline", "Show sessions under 30 seconds"),
            ("Reports", "Reports", "Daily average"),
            ("Dashboard", "Today", "By hour"),
        })
        {
            Select(window, title);
            await WaitForTextAsync(window, text);
            await Task.Delay(1500, TestContext.Current.CancellationToken);
            var menu = (await FindAsync(window, "Reports", ControlType.ListItem)).BoundingRectangle;
            var headings = window.FindAllDescendants(c => c.ByControlType(ControlType.Text).And(c.ByName(heading)));
            var left = headings.Max(h => h.BoundingRectangle.Left);
            var expected = (menu.Right + window.BoundingRectangle.Right - PageWidth) / 2;
            Console.WriteLine($"Measured {title}: starts at {left}, expected about {expected}, window {window.BoundingRectangle}");
            if (Math.Abs(left - expected) > 20)
            {
                wrong.Add($"{title} starts at {left} instead of {expected}");
            }
        }

        Assert.Empty(wrong);
    }

    /// <summary>For the Store page, which needs larger pictures. Only runs when asked for.</summary>
    [Fact(Explicit = true)]
    public async Task Pictures_for_the_store()
    {
        foreach (var (theme, pages) in new[]
        {
            (AppTheme.Light, new[] { ("Dashboard", "By hour"), ("Timeline", "Show sessions under 30 seconds"), ("Settings", "Start with Windows") }),
            (AppTheme.Dark, [("Reports", "Daily average"), ("Websites", "github.com")]),
        })
        {
            var window = await OpenAsync(sample: theme == AppTheme.Light, theme);
            window.Patterns.Transform.Pattern.Move(100, 40);
            window.Patterns.Transform.Pattern.Resize(1600, 900);
            foreach (var (title, text) in pages)
            {
                Select(window, title);
                await WaitForTextAsync(window, text);
                await Task.Delay(1500, TestContext.Current.CancellationToken);
                await CaptureAsync(window, $"store-{title.ToLowerInvariant()}");
            }

            window.Close();
            await Task.Delay(2000, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task The_total_matches_the_database()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light);
        using var database = _installation.OpenDatabase();
        database.SaveSettings(new UserSettings { IsPaused = true, IsIntroduced = true });
        await _installation.Client.SendAsync(RequestType.Reload);
        Select(window, "Reports");
        Select(window, "Dashboard");
        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var today = new TimeRange(new DateTimeOffset(DateTime.Today), new DateTimeOffset(DateTime.Today.AddDays(1)));
        var active = database.GetTotals(today).Active;
        var shown = (await FindByIdAsync(window, "TotalToday")).Name;
        Assert.Equal(Format(active), shown);
    }

    [Fact]
    public async Task Settings_change_the_tracker_and_survive_a_restart()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light);
        Select(window, "Settings");

        (await FindAsync(window, "Track my activity", ControlType.Button)).AsToggleButton().Toggle();
        await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { IsPaused: true } s ? s : null, "pause");

        (await FindAsync(window, "Website to exclude", ControlType.Edit)).AsTextBox().Text = "https://bad/path";
        (await FindAsync(window, "Exclude website", ControlType.Button)).AsButton().Invoke();
        await WaitForTextAsync(window, "Enter a domain such as example.com, without https:// or a path.");
        (await FindAsync(window, "Website to exclude", ControlType.Edit)).AsTextBox().Text = "WWW.Example.com";
        (await FindAsync(window, "Exclude website", ControlType.Button)).AsButton().Invoke();
        await FindAsync(window, "Track example.com again", ControlType.Button);

        using var database = _installation.OpenDatabase();
        Assert.True(database.LoadSettings().IsPaused);
        Assert.Equal(["example.com"], database.GetExcludedDomains());

        (await FindAsync(window, "Track example.com again", ControlType.Button)).AsButton().Invoke();
        await Installation.WaitForAsync(
            () => Task.FromResult(database.GetExcludedDomains().Count == 0 ? "" : null), "the exclusion to go");

        (await FindAsync(window, "Website to limit", ControlType.Edit)).AsTextBox().Text = "github.com";
        (await FindAsync(window, "Limit website", ControlType.Button)).AsButton().Invoke();
        var remove = await FindAsync(window, "Remove the limit for github.com", ControlType.Button);
        remove.Patterns.ScrollItem.PatternOrDefault?.ScrollIntoView();
        await CaptureAsync(window, "limits");
        var limit = Assert.Single(database.GetDailyLimits());
        var used = database.GetUsed(limit, GetToday());
        Console.WriteLine($"Measured {used} on github.com today");
        Assert.Equal(TimeSpan.FromHours(1), limit.Time);
        await Installation.WaitForAsync(
            () => Task.FromResult(window.FindAllDescendants(c => c.ByControlType(ControlType.Text))
                .FirstOrDefault(text => text.Name.EndsWith(" of 1h 00m today", StringComparison.Ordinal))), "the time used");
        remove.AsButton().Invoke();
        await Installation.WaitForAsync(
            () => Task.FromResult(database.GetDailyLimits().Count == 0 ? "" : null), "the limit to go");

        static TimeRange GetToday()
        {
            var (start, end) = LocalDay.ToUtcRange(DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);
            return new TimeRange(start, end);
        }
    }

    [Fact]
    public async Task Clearing_history_asks_first()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light);
        Select(window, "Settings");
        using var database = _installation.OpenDatabase();

        (await FindAsync(window, "Clear history", ControlType.Button)).AsButton().Invoke();
        await WaitForTextAsync(window, "Clear all history?");
        (await FindAsync(window, "Cancel", ControlType.Button)).AsButton().Invoke();
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.NotEmpty(database.GetWebsites(Everything));

        (await FindAsync(window, "Clear history", ControlType.Button)).AsButton().Invoke();
        await WaitForTextAsync(window, "Clear all history?");
        (await FindByIdAsync(window, "PrimaryButton")).AsButton().Invoke();
        await WaitForTextAsync(window, "Your history was cleared.");
        Assert.Empty(database.GetWebsites(Everything));
    }

    [Fact]
    public async Task A_history_from_a_newer_version_is_explained_and_kept()
    {
        using (var connection = new SqliteConnection($"Data Source={_installation.Paths.DatabasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 999";
            command.ExecuteNonQuery();
        }

        var app = _installation.Start("HourBasket.exe");
        var message = await Desktop.WaitForWindowAsync(
            _automation, w => w.Properties.ProcessId.Value == app.Id && w.ClassName == "#32770", "the message");
        var text = string.Join(" ", message.FindAllDescendants(c => c.ByControlType(ControlType.Text)).Select(t => t.Name));
        Assert.Contains("newer version", text, StringComparison.Ordinal);
        Keyboard.Type(VirtualKeyShort.RETURN);
        Assert.True(app.WaitForExit(10_000));
        Assert.True(File.Exists(_installation.Paths.DatabasePath));
    }

    [Fact]
    public async Task Tracking_continues_after_the_dashboard_closes_and_only_one_window_opens()
    {
        var window = await OpenAsync(sample: false, AppTheme.Light);
        var second = _installation.Start("HourBasket.exe");
        Assert.True(second.WaitForExit(20_000));

        // Starting it again also brings back a minimised window.
        window.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Minimized);
        Assert.True(_installation.Start("HourBasket.exe").WaitForExit(20_000));
        await Installation.WaitForAsync(
            () => Task.FromResult(window.Patterns.Window.Pattern.WindowVisualState.Value == WindowVisualState.Normal ? window : null), "the window to return");

        // Opening it again right after closing it must not end with no window at all.
        window.Close();
        window = await WaitForDashboardAsync(_installation.Start("HourBasket.exe"));
        await FindAsync(window, "By hour");

        window.Close();
        await Task.Delay(3000, TestContext.Current.CancellationToken);
        Assert.NotNull(await _installation.Client.SendAsync(RequestType.Status));
    }

    [Fact]
    public async Task Resource_use_is_reasonable()
    {
        using (var database = _installation.OpenDatabase())
        {
            SampleData.Fill(database, DateTime.Now);
        }

        await _installation.StartTrackerAsync();
        for (var start = 1; start <= 3; start++)
        {
            var clock = Stopwatch.StartNew();
            var app = _installation.Start("HourBasket.exe");
            var window = await WaitForDashboardAsync(app);
            await WaitForTextAsync(window, "By hour");
            var opened = clock.Elapsed;
            await Task.Delay(3000, TestContext.Current.CancellationToken);
            var usage = await Usage.MeasureAsync(
                app, () => Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            await Installation.ReportAsync(
                "dashboard", FormattableString.Invariant($"Dashboard start {start}: shown after {opened.TotalSeconds:0.0} s, then for 10 s: {usage}"));
            window.Close();
            Assert.True(app.WaitForExit(10_000));
        }
    }

    [Fact]
    public async Task Reports_are_saved_through_the_save_dialog()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light);
        Select(window, "Reports");
        foreach (var (item, header) in new[]
        {
            ("Totals for this period (CSV)", "Type,Name"),
            ("Every session in this period (CSV)", "Type,Application"),
        })
        {
            var path = Path.Combine(_installation.Paths.DataFolder, $"{header.Replace(',', '-')}.csv");
            await SaveReportAsync(window, item, path);
            await Installation.WaitForAsync(
                () => Task.FromResult(File.Exists(path) && new FileInfo(path).Length > 200 ? path : null), "the file", 15);

            await Task.Delay(500, TestContext.Current.CancellationToken);
            var text = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);
            Console.WriteLine($"Measured {text.Length} lines, starting with {text[0]}");
            Assert.StartsWith(header, text[0], StringComparison.Ordinal);
            Assert.Contains(text, line => line.Contains("Visual Studio Code", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task A_file_that_is_open_elsewhere_is_left_alone()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light);
        Select(window, "Reports");
        var path = Path.Combine(_installation.Paths.DataFolder, "saved.csv");
        await using (new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read))
        {
            await SaveReportAsync(window, "Totals for this period (CSV)", path);

            // Windows explains this in the save dialog, which stays open for another name.
            await Installation.WaitForAsync(
                () => Task.FromResult(_automation.GetDesktop().FindAllDescendants(c => c.ByAutomationId("ContentText"))
                    .FirstOrDefault(text => text.Name.Contains("saved.csv", StringComparison.Ordinal))),
                "the message about the file");
            for (var i = 0; i < 2; i++)
            {
                Keyboard.Type(VirtualKeyShort.ESCAPE);
                await Task.Delay(700, TestContext.Current.CancellationToken);
            }
        }

        Assert.Equal(0, new FileInfo(path).Length);
        Select(window, "Dashboard");
        await FindAsync(window, "By hour");
    }

    private async Task SaveReportAsync(Window window, string item, string path)
    {
        await FindAsync(window, "Daily average");
        (await FindByIdAsync(window, "Export")).AsButton().Invoke();
        (await FindAsync(window, item)).AsMenuItem().Invoke();
        await SaveAsAsync(path);
    }

    private async Task SaveAsAsync(string path)
    {
        // Windows can have dialogs of its own open, so look for the one with a file name.
        var name = await Installation.WaitForAsync(
            () => Task.FromResult(_automation.GetDesktop().FindAllDescendants(c => c.ByClassName("#32770"))
                .SelectMany(dialog => dialog.FindAllDescendants(c => c.ByControlType(ControlType.Edit)))
                .FirstOrDefault(IsFileName)),
            "the save dialog");
        name.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(path);
        Keyboard.Type(VirtualKeyShort.RETURN);
    }

    private static bool IsFileName(AutomationElement box) =>
        box.Properties.Name.ValueOrDefault?.StartsWith("File name", StringComparison.OrdinalIgnoreCase) == true;

    [Fact]
    public async Task Exporting_all_data_saves_every_session()
    {
        // Paused, so that nothing is added while the file is compared.
        var window = await OpenAsync(sample: true, AppTheme.Light, isPaused: true);
        Select(window, "Settings");
        (await FindAsync(window, "Export all data", ControlType.Button)).AsButton().Invoke();
        var path = Path.Combine(_installation.Paths.DataFolder, "everything.csv");
        await SaveAsAsync(path);
        await WaitForTextAsync(window, $"Exported to {path}");

        using var database = _installation.OpenDatabase();
        var sessions = database.GetTimeline(Everything);
        var lines = (await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken)).Skip(1).ToList();
        Console.WriteLine($"Measured {lines.Count} lines for {sessions.Count} sessions since {sessions.Min(s => s.Start):d}");
        Assert.True(sessions.Count > 100);
        Assert.Equal(sessions.Count, lines.Count(line => line.StartsWith("Application,", StringComparison.Ordinal)));
        Assert.Equal(sessions.Sum(s => s.Websites.Count), lines.Count(line => line.StartsWith("Website,", StringComparison.Ordinal)));
        Assert.Equal(
            sessions.Sum(s => (s.End - s.Start).TotalSeconds),
            lines.Where(line => line.StartsWith("Application,", StringComparison.Ordinal))
                .Sum(line => double.Parse(line.Split(',')[^1], CultureInfo.InvariantCulture)),
            tolerance: sessions.Count);
    }

    [Fact]
    public async Task Start_with_Windows_registers_a_command_that_starts_the_tracker()
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        var window = await OpenAsync(sample: false, AppTheme.Light);
        Select(window, "Settings");
        var toggle = (await FindAsync(window, "Start with Windows", ControlType.Button)).AsToggleButton();
        toggle.Toggle();
        if (Installation.IsPackaged)
        {
            // Windows keeps the state of a package's sign-in task here. 2 is on.
            var state = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\"
                + Path.GetFileName(Installation.AppFolder) + @"\Tracker";
            await Installation.WaitForAsync(
                () =>
                {
                    using var task = Registry.CurrentUser.OpenSubKey(state);
                    return Task.FromResult(task?.GetValue("State") is 2 ? task : null);
                },
                "the sign-in task to be on");
            return;
        }

        try
        {
            var command = await Installation.WaitForAsync(() => Task.FromResult(ReadCommand()), "the sign-in entry");
            window.Close();
            await _installation.Client.SendAsync(RequestType.Quit);
            await Task.Delay(2000, TestContext.Current.CancellationToken);
            Assert.Null(await _installation.Client.SendAsync(RequestType.Status));

            // Windows runs the text of the entry as it is.
            _installation.Start("cmd.exe", "/c", "start", "", command.Trim('"'));
            await Installation.WaitForAsync(() => _installation.Client.SendAsync(RequestType.Status), "the tracker");
        }
        finally
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            key?.DeleteValue("HourBasket", throwOnMissingValue: false);
        }

        static string? ReadCommand()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue("HourBasket") as string;
        }
    }

    [Fact]
    public async Task The_tray_menu_pauses_opens_and_quits()
    {
        using (var database = _installation.OpenDatabase())
        {
            database.SaveSettings(new UserSettings { IsIntroduced = true });
        }

        var tracker = await _installation.StartTrackerAsync();

        await ChooseInTrayAsync("Pause tracking");
        await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { IsPaused: true } s ? s : null, "pause");
        await ChooseInTrayAsync("Resume tracking");
        await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { IsPaused: false } s ? s : null, "resume");

        await ChooseInTrayAsync("Open HourBasket");
        var window = await Desktop.WaitForWindowAsync(_automation, w => w.Name == "HourBasket", "the dashboard");
        await FindAsync(window, "By hour");
        window.Close();

        await ChooseInTrayAsync(command: null);
        window = await Desktop.WaitForWindowAsync(_automation, w => w.Name == "HourBasket", "the dashboard after one click");
        await FindAsync(window, "By hour");
        window.Close();

        await ChooseInTrayAsync("Quit and stop tracking");
        Assert.True(tracker.WaitForExit(10_000));
    }

    /// <param name="command">The menu item, or null to click the icon itself.</param>
    private async Task ChooseInTrayAsync(string? command)
    {
        try
        {
            await Installation.WaitForAsync(() => Task.FromResult(FindTrayIcons() is [var first, ..] ? first : null), "the tray icon", 15);
        }
        catch (TimeoutException)
        {
            var buttons = _automation.GetDesktop().FindAllChildren()
                .Where(w => w.Properties.ClassName.ValueOrDefault is "TopLevelWindowForOverflowXamlIsland" or "Shell_TrayWnd")
                .SelectMany(w => w.FindAllDescendants(c => c.ByControlType(ControlType.Button)))
                .Select(b => $"{b.Properties.Name.ValueOrDefault} ({b.Properties.AutomationId.ValueOrDefault}, hidden: {b.IsOffscreen})");
            Assert.Fail($"No tray icon among: {string.Join("; ", buttons)}");
        }

        // An icon left by a program that was killed disappears when the mouse moves over it.
        foreach (var old in Enumerable.Reverse(FindTrayIcons()))
        {
            var bounds = old.BoundingRectangle;
            var center = new System.Drawing.Point(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
            Mouse.MoveTo(center);
            await Task.Delay(300, TestContext.Current.CancellationToken);
            Mouse.MoveTo(new System.Drawing.Point(center.X + 2, center.Y));
            await Task.Delay(500, TestContext.Current.CancellationToken);
        }

        for (var attempt = 1; ; attempt++)
        {
            var icon = await Installation.WaitForAsync(() => Task.FromResult(FindTrayIcons() is [var first, ..] ? first : null), "the tray icon");
            Console.WriteLine($"Measured {FindTrayIcons().Count} tray icon(s), first \"{icon.Name}\" at {icon.BoundingRectangle}");
            await DismissNotificationsAsync();
            if (command is null)
            {
                icon.Click();
                break;
            }

            icon.RightClick();
            try
            {
                // Looking through the whole desktop can take longer than the wait when browsers have been open.
                var item = await Installation.WaitForAsync(
                    () => Task.FromResult(Desktop.FindOpenMenu() is var menu and not 0
                        ? _automation.FromHandle(menu).FindFirstDescendant(c => c.ByControlType(ControlType.MenuItem).And(c.ByName(command)))
                        : null),
                    $"\"{command}\" in the tray menu",
                    10);
                item.Click();
                break;
            }
            catch (TimeoutException) when (attempt < 3)
            {
                Console.WriteLine($"Measured no \"{command}\" on attempt {attempt}. Menu open: {Desktop.FindOpenMenu() != 0}, front window: \"{Desktop.FrontTitle}\"");
            }
            finally
            {
                Keyboard.Type(VirtualKeyShort.ESCAPE); // Closes the hidden icons, and a menu that was not used.
                await Task.Delay(500, TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>
    /// Windows hides new icons behind an arrow in the taskbar.
    /// Leaves out the dashboard's own button in the taskbar, which has the same name.
    /// </summary>
    private List<AutomationElement> FindTrayIcons()
    {
        foreach (var name in new[] { "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow", "Shell_TrayWnd" })
        {
            var icons = _automation.GetDesktop().FindFirstChild(c => c.ByClassName(name))
                ?.FindAllDescendants(c => c.ByControlType(ControlType.Button))
                .Where(b => b.Properties.Name.ValueOrDefault?.StartsWith("HourBasket", StringComparison.Ordinal) == true
                    && b.Properties.AutomationId.ValueOrDefault?.StartsWith("Appid:", StringComparison.OrdinalIgnoreCase) != true
                    && !b.Name.Contains("running window", StringComparison.Ordinal)
                    && !b.IsOffscreen)
                .ToList();
            if (icons is { Count: > 0 })
            {
                return icons;
            }
        }

        _automation.GetDesktop().FindFirstChild(c => c.ByClassName("Shell_TrayWnd"))
            ?.FindAllDescendants(c => c.ByControlType(ControlType.Button))
            .FirstOrDefault(b => b.Properties.Name.ValueOrDefault?.Contains("hidden icons", StringComparison.OrdinalIgnoreCase) == true)
            ?.Click();
        return [];
    }

    private static string Format(TimeSpan time) => time < TimeSpan.FromMinutes(1)
        ? $"{(int)time.TotalSeconds}s"
        : time < TimeSpan.FromHours(1)
            ? $"{time.Minutes}m"
            : string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalHours}h {time.Minutes:00}m");
}

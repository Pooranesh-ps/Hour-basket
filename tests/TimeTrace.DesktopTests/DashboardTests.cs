using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using Microsoft.Win32;
using TimeTrace.Core.Messaging;
using TimeTrace.Database;

namespace TimeTrace.DesktopTests;

/// <summary>Drives the real dashboard the way a person would.</summary>
public sealed class DashboardTests : DesktopTest
{
    [Fact]
    public async Task Without_data_the_dashboard_says_so()
    {
        // Paused, because the dashboard itself would be recorded within seconds.
        var window = await OpenAsync(sample: false, AppTheme.Light, isPaused: true);

        await WaitForTextAsync(window, "Nothing recorded yet today. Your time appears here as you use your computer.");
        await CaptureAsync(window, "empty");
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

    [Fact]
    public async Task The_total_matches_the_database()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light);
        using var database = _installation.OpenDatabase();
        database.SaveSettings(new UserSettings { IsPaused = true });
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
    public async Task Tracking_continues_after_the_dashboard_closes_and_only_one_window_opens()
    {
        var window = await OpenAsync(sample: false, AppTheme.Light);
        var second = _installation.Start("TimeTrace.exe");
        Assert.True(second.WaitForExit(20_000));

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
            var app = _installation.Start("TimeTrace.exe");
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
            try
            {
                await Installation.WaitForAsync(
                    () => Task.FromResult(File.Exists(path) && new FileInfo(path).Length > 200 ? path : null), "the file", 15);
            }
            catch (TimeoutException)
            {
                Assert.Fail($"Not saved. Files: {string.Join(", ", Directory.GetFiles(_installation.Paths.DataFolder))}. Window: {Describe(window)}");
            }

            await Task.Delay(500, TestContext.Current.CancellationToken);
            var text = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);
            Console.WriteLine($"Measured {text.Length} lines, starting with {text[0]}");
            Assert.StartsWith(header, text[0], StringComparison.Ordinal);
            Assert.Contains(text, line => line.Contains("Visual Studio Code", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Saving_over_a_file_that_is_open_elsewhere_explains_why_it_fails()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light);
        Select(window, "Reports");
        var path = Path.Combine(_installation.Paths.DataFolder, "saved.csv");
        await using (new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read))
        {
            await SaveReportAsync(window, "Totals for this period (CSV)", path);

            await Task.Delay(4000, TestContext.Current.CancellationToken);
            foreach (var dialog in _automation.GetDesktop().FindAllDescendants(c => c.ByClassName("#32770")))
            {
                Console.WriteLine($"Measured dialog \"{dialog.Name}\": {Describe(dialog)}");
            }

            Console.WriteLine($"Measured window: {Describe(window)}");
            await FindAsync(window, "The file could not be saved");
        }
    }

    private async Task SaveReportAsync(Window window, string item, string path)
    {
        await FindAsync(window, "Daily average");
        (await FindByIdAsync(window, "Export")).AsButton().Invoke();
        (await FindAsync(window, item)).AsMenuItem().Invoke();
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

    private static string Describe(AutomationElement dialog) => string.Join("; ", dialog.FindAllDescendants()
        .Select(e => $"{e.Properties.ControlType.ValueOrDefault} {e.Properties.AutomationId.ValueOrDefault} {e.Properties.Name.ValueOrDefault}").Take(80));

    [Fact]
    public async Task Start_with_Windows_registers_a_command_that_starts_the_tracker()
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        var window = await OpenAsync(sample: false, AppTheme.Light);
        Select(window, "Settings");
        var toggle = (await FindAsync(window, "Start with Windows", ControlType.Button)).AsToggleButton();
        toggle.Toggle();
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
            key?.DeleteValue("TimeTrace", throwOnMissingValue: false);
        }

        static string? ReadCommand()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue("TimeTrace") as string;
        }
    }

    [Fact]
    public async Task The_tray_menu_pauses_opens_and_quits()
    {
        var tracker = await _installation.StartTrackerAsync();

        await ChooseInTrayAsync("Pause tracking");
        await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { IsPaused: true } s ? s : null, "pause");
        await ChooseInTrayAsync("Resume tracking");
        await Installation.WaitForAsync(
            async () => await _installation.Client.SendAsync(RequestType.Status) is { IsPaused: false } s ? s : null, "resume");

        await ChooseInTrayAsync("Open TimeTrace");
        var window = await Desktop.WaitForWindowAsync(_automation, w => w.Name == "TimeTrace", "the dashboard");
        await FindAsync(window, "By hour");
        window.Close();

        await ChooseInTrayAsync("Quit and stop tracking");
        Assert.True(tracker.WaitForExit(10_000));
    }

    private async Task ChooseInTrayAsync(string command)
    {
        // An icon left by a program that was killed disappears when the mouse reaches it.
        var icon = await Installation.WaitForAsync(() => Task.FromResult(FindTrayIcon()), "the tray icon");
        for (var i = 0; i < 20; i++)
        {
            Mouse.MoveTo(icon.GetClickablePoint());
            await Task.Delay(700, TestContext.Current.CancellationToken);
            var found = await Installation.WaitForAsync(() => Task.FromResult(FindTrayIcon()), "the tray icon");
            if (found.BoundingRectangle == icon.BoundingRectangle && i > 0)
            {
                break;
            }

            icon = found;
        }

        icon.RightClick();
        var item = await Installation.WaitForAsync(
            () => Task.FromResult(_automation.GetDesktop().FindFirstDescendant(
                c => c.ByControlType(ControlType.MenuItem).And(c.ByName(command)))),
            $"\"{command}\" in the tray menu");
        item.Click();
        await Task.Delay(500, TestContext.Current.CancellationToken);
    }

    /// <summary>Windows hides new icons behind an arrow in the taskbar.</summary>
    private AutomationElement? FindTrayIcon()
    {
        foreach (var name in new[] { "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow", "Shell_TrayWnd" })
        {
            var icon = _automation.GetDesktop().FindFirstChild(c => c.ByClassName(name))
                ?.FindAllDescendants(c => c.ByControlType(ControlType.Button))
                .FirstOrDefault(b => b.Properties.Name.ValueOrDefault?.StartsWith("TimeTrace", StringComparison.Ordinal) == true);
            if (icon is { IsOffscreen: false })
            {
                return icon;
            }
        }

        _automation.GetDesktop().FindFirstChild(c => c.ByClassName("Shell_TrayWnd"))
            ?.FindAllDescendants(c => c.ByControlType(ControlType.Button))
            .FirstOrDefault(b => b.Properties.Name.ValueOrDefault?.Contains("hidden icons", StringComparison.OrdinalIgnoreCase) == true)
            ?.Click();
        return null;
    }

    private static string Format(TimeSpan time) => time < TimeSpan.FromMinutes(1)
        ? $"{(int)time.TotalSeconds}s"
        : time < TimeSpan.FromHours(1)
            ? $"{time.Minutes}m"
            : string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalHours}h {time.Minutes:00}m");

    private static void Select(Window window, string page) =>
        window.FindFirstDescendant(c => c.ByControlType(ControlType.ListItem).And(c.ByName(page)))!
            .Patterns.SelectionItem.Pattern.Select();

    private static Task<AutomationElement> WaitForTextAsync(Window window, string text) => FindAsync(window, text);

    private static Task<AutomationElement> FindAsync(Window window, string name, ControlType? type = null) =>
        Installation.WaitForAsync(
            () =>
            {
                try
                {
                    return Task.FromResult(type is { } wanted
                        ? window.FindFirstDescendant(c => c.ByControlType(wanted).And(c.ByName(name)))
                        : window.FindFirstDescendant(c => c.ByName(name)));
                }
                catch (COMException)
                {
                    return Task.FromResult<AutomationElement?>(null); // The page changed while it was being read.
                }
            },
            $"\"{name}\"",
            seconds: 20)!;

    private static Task<AutomationElement> FindByIdAsync(Window window, string id) =>
        Installation.WaitForAsync(
            () => Task.FromResult(window.FindFirstDescendant(c => c.ByAutomationId(id))), id, seconds: 20)!;

    private static async Task CaptureAsync(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("TIMETRACE_RESULTS") is { } results)
        {
            await Desktop.BringToFrontAsync(window);
            Capture.Element(window).ToFile(Path.Combine(results, $"{name}.png"));
        }
    }

    private async Task<Window> OpenAsync(bool sample, AppTheme theme, bool isPaused = false)
    {
        using (var database = _installation.OpenDatabase())
        {
            database.SaveSettings(new UserSettings { Theme = theme, IsPaused = isPaused });
            if (sample)
            {
                SampleData.Fill(database, DateTime.Now);
            }
        }

        return await WaitForDashboardAsync(_installation.Start("TimeTrace.exe"));
    }

    private Task<Window> WaitForDashboardAsync(Process app) =>
        Desktop.WaitForWindowAsync(
            _automation,
            w =>
            {
                Assert.False(app.HasExited, "The dashboard closed by itself.");
                return w.Properties.ProcessId.Value == app.Id && w.Name == "TimeTrace";
            },
            "the dashboard");
}

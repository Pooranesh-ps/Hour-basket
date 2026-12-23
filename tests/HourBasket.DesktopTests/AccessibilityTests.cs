using System.Drawing;
using System.Runtime.InteropServices;
using Axe.Windows.Automation;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using HourBasket.Database;

namespace HourBasket.DesktopTests;

/// <summary>The dashboard without a mouse, for a screen reader, on a scaled display and in a small window.</summary>
public sealed class AccessibilityTests : DashboardTest
{
    private static readonly string[] Pages = ["Dashboard", "Applications", "Websites", "Timeline", "Reports", "Settings"];

    /// <summary>What Tab has to reach on each page, by name.</summary>
    private static readonly Dictionary<string, string[]> Controls = new()
    {
        ["Dashboard"] = [],
        ["Applications"] = ["Sort by"],
        ["Websites"] = ["Search websites", "Browser", "Sort by"],
        ["Timeline"] = ["Previous day", "Day", "Show sessions under 30 seconds"],
        ["Reports"] = ["Export", "Week", "Previous period"],
        ["Settings"] =
        [
            "Track my activity", "Start with Windows", "Idle threshold", "Count video as active time", "Open extension folder",
            "Website to exclude", "Exclude website", "App to exclude", "Theme", "Open data folder", "Export all data", "Clear history",
        ],
    };

    [Fact]
    public async Task Every_control_is_reached_with_the_keyboard_and_has_a_name()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light, isPaused: true);
        await Desktop.BringToFrontAsync(window);
        var problems = new List<string>();
        foreach (var page in Pages)
        {
            Select(window, page);
            await Task.Delay(1500, TestContext.Current.CancellationToken);
            window.FindFirstDescendant(c => c.ByControlType(ControlType.ListItem).And(c.ByName(page)))!.Focus();
            var reached = new List<string>();
            for (var i = 0; i < 40; i++)
            {
                Keyboard.Type(VirtualKeyShort.TAB);
                await Task.Delay(120, TestContext.Current.CancellationToken);
                var focused = _automation.FocusedElement();
                var name = focused.Properties.Name.ValueOrDefault ?? "";
                if (name == page && focused.ControlType == ControlType.ListItem)
                {
                    break;
                }

                reached.Add(name);
                if (string.IsNullOrWhiteSpace(name) || name.Contains(" { ", StringComparison.Ordinal))
                {
                    problems.Add($"{page}: {focused.ControlType} {focused.Properties.AutomationId.ValueOrDefault} is called \"{name}\"");
                }
                else if (focused.Properties.IsOffscreen.ValueOrDefault || !window.BoundingRectangle.IntersectsWith(focused.BoundingRectangle))
                {
                    problems.Add($"{page}: \"{name}\" has the focus out of sight");
                }
            }

            Console.WriteLine($"Measured Tab on {page}: {string.Join(" | ", reached)}");
            problems.AddRange(Controls[page].Except(reached).Select(name => $"{page}: Tab does not reach \"{name}\""));
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public async Task The_keyboard_scrolls_the_dashboard_and_opens_a_history()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light, isPaused: true);
        await Desktop.BringToFrontAsync(window);
        await FindAsync(window, "By hour");
        window.Patterns.Transform.Pattern.Resize(1100, 500); // Too low for the whole page.
        var problems = new List<string>();

        window.FindFirstDescendant(c => c.ByControlType(ControlType.ListItem).And(c.ByName("Dashboard")))!.Focus();
        for (var i = 0; i < 10 && Scrolled() <= 0; i++)
        {
            Keyboard.Type(VirtualKeyShort.TAB);
            await Task.Delay(150, TestContext.Current.CancellationToken);
            Keyboard.Type(VirtualKeyShort.NEXT);
            await Task.Delay(500, TestContext.Current.CancellationToken);
        }

        if (Scrolled() <= 0)
        {
            problems.Add("Page Down does not scroll the dashboard");
        }

        Select(window, "Applications");
        await FindAsync(window, "Visual Studio Code");
        (await FindByIdAsync(window, "List")).FindFirstDescendant(c => c.ByControlType(ControlType.ListItem))!.Focus();
        Keyboard.Type(VirtualKeyShort.RETURN);
        await WaitForTextAsync(window, "Track this app");
        Keyboard.TypeSimultaneously(VirtualKeyShort.ALT, VirtualKeyShort.LEFT);
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        if (window.FindFirstDescendant(c => c.ByAutomationId("List")) is null)
        {
            problems.Add("Alt+Left does not go back from a history");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));

        double Scrolled() => window.FindAllDescendants()
            .Where(e => e.Patterns.Scroll.IsSupported && e.ControlType == ControlType.Pane)
            .Select(e => e.Patterns.Scroll.Pattern.VerticalScrollPercent.ValueOrDefault)
            .DefaultIfEmpty(-1).Max();
    }

    [Fact]
    public async Task Messages_are_announced_to_screen_readers()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light, isPaused: true);
        Select(window, "Settings");
        var said = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var handler = window.RegisterAutomationEvent(
            _automation.EventLibrary.Element.LiveRegionChangedEvent, TreeScope.Descendants,
            (element, _) => said.Enqueue(element.Properties.Name.ValueOrDefault ?? ""));

        (await FindAsync(window, "Website to exclude", ControlType.Edit)).AsTextBox().Text = "https://bad/path";
        (await FindAsync(window, "Exclude website", ControlType.Button)).AsButton().Invoke();
        await WaitForSaidAsync("Enter a domain such as example.com, without https:// or a path.");
        (await FindAsync(window, "Resume", ControlType.Button)).AsButton().Invoke();
        await WaitForSaidAsync("Tracking in the background.");

        Task WaitForSaidAsync(string text) =>
            Installation.WaitForAsync(() => Task.FromResult(said.Contains(text) ? text : null), $"\"{text}\" to be said", 10);
    }

    [Fact]
    public async Task Accessibility_checks_find_nothing()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light, isPaused: true);
        var scanner = ScannerFactory.CreateScanner(Config.Builder.ForProcessId(window.Properties.ProcessId.Value).Build());
        var problems = new List<string>();
        foreach (var page in Pages.Append("History"))
        {
            if (page == "History")
            {
                Select(window, "Applications");
                (await FindAsync(window, "Visual Studio Code")).Click();
                await WaitForTextAsync(window, "Track this app");
            }
            else
            {
                Select(window, page);
            }

            await Task.Delay(1500, TestContext.Current.CancellationToken);
            foreach (var error in scanner.Scan(null).WindowScanOutputs.SelectMany(output => output.Errors))
            {
                var element = string.Join(", ", error.Element.Properties
                    .Where(p => p.Key is "Name" or "AutomationId" or "ClassName" or "LocalizedControlType").Select(p => $"{p.Key} {p.Value}"));
                problems.Add($"{page}: {error.Rule.ID}: {error.Rule.Description} [{element}]");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public async Task Pages_fit_on_a_scaled_display()
    {
        Desktop.SetScaleSteps(3);
        try
        {
            await Task.Delay(3000, TestContext.Current.CancellationToken);
            var window = await OpenAsync(sample: true, AppTheme.Light, isPaused: true);
            var scale = Desktop.GetDpiForWindow(window.Properties.NativeWindowHandle.Value) / 96.0;
            Console.WriteLine($"Measured scaling {scale:P0}, window {window.BoundingRectangle}, screen {_automation.GetDesktop().BoundingRectangle}");
            Assert.SkipWhen(scale < 1.5, $"This screen is too small for more than {scale:P0}.");
            await CheckLayoutAsync(window, "scaled", scale);
        }
        finally
        {
            Desktop.SetScaleSteps(0);
            await Task.Delay(3000, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Pages_fit_in_the_smallest_window()
    {
        var window = await OpenAsync(sample: true, AppTheme.Light, isPaused: true);
        window.Patterns.Transform.Pattern.Resize(200, 200);
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Console.WriteLine($"Measured the smallest window {window.BoundingRectangle}");
        await CheckLayoutAsync(window, "small", 1);
    }

    /// <summary>Finds text and controls that are cut off, squeezed or on top of each other.</summary>
    private static async Task CheckLayoutAsync(Window window, string name, double scale)
    {
        var problems = new List<string>();
        foreach (var page in Pages)
        {
            if (window.FindFirstDescendant(c => c.ByControlType(ControlType.ListItem).And(c.ByName(page))) is null)
            {
                await OpenMenuAsync(window);
            }

            Select(window, page);
            await Task.Delay(1500, TestContext.Current.CancellationToken);
            var frame = window.BoundingRectangle;
            Mouse.MoveTo(new Point(frame.X + (frame.Width / 2), frame.Y + 10)); // Off the page, so it shows no tooltips.
            await Task.Delay(500, TestContext.Current.CancellationToken);
            await CaptureAsync(window, $"{name}-{page.ToLowerInvariant()}");
            var tips = window.FindAllDescendants(c => c.ByControlType(ControlType.ToolTip))
                .Select(tip => tip.Properties.Name.ValueOrDefault).ToHashSet();
            var items = window.FindAllDescendants(c => c.ByControlType(ControlType.Text).Or(c.ByControlType(ControlType.Button))
                    .Or(c.ByControlType(ControlType.ComboBox)).Or(c.ByControlType(ControlType.CheckBox)).Or(c.ByControlType(ControlType.Edit)))
                .Select(Read).Where(item => item.Name.Length > 0 && !tips.Contains(item.Name) && !item.IsOffscreen).ToList();
            foreach (var item in items)
            {
                if (item.Bounds.Left < frame.Left || item.Bounds.Right > frame.Right)
                {
                    problems.Add($"{name} {page}: \"{item.Name}\" is cut off at {item.Bounds} in {frame}");
                }
                else if (item.Type == ControlType.Text && item.Name.Length > 3 && item.Bounds.Width < 24 * scale)
                {
                    problems.Add($"{name} {page}: \"{item.Name}\" is only {item.Bounds.Width} wide");
                }
            }

            // Text inside a control lies on top of it, so compare text with text and controls with controls.
            foreach (var group in items.GroupBy(item => item.Type == ControlType.Text))
            {
                var list = group.ToList();
                problems.AddRange(
                    from first in Enumerable.Range(0, list.Count)
                    from second in Enumerable.Range(first + 1, list.Count - first - 1)
                    let shared = Rectangle.Intersect(list[first].Bounds, list[second].Bounds)
                    where shared.Width > 3 * scale && shared.Height > 6 * scale
                        && !list[first].Bounds.Contains(list[second].Bounds) && !list[second].Bounds.Contains(list[first].Bounds)
                    select $"{name} {page}: \"{list[first].Name}\" and \"{list[second].Name}\" overlap at {shared}");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Distinct()));
    }

    /// <summary>A small window hides its menu behind a button.</summary>
    private static async Task OpenMenuAsync(Window window)
    {
        var button = window.FindAllDescendants(c => c.ByControlType(ControlType.Button))
            .FirstOrDefault(b => b.Properties.AutomationId.ValueOrDefault?.Contains("Pane", StringComparison.Ordinal) == true);
        Assert.True(button is not null, "There is no menu button.");
        button.AsButton().Invoke();
        await Task.Delay(700, TestContext.Current.CancellationToken);
    }

    private static (string Name, ControlType Type, Rectangle Bounds, bool IsOffscreen) Read(AutomationElement element)
    {
        try
        {
            return (element.Properties.Name.ValueOrDefault ?? "", element.ControlType, element.BoundingRectangle, element.Properties.IsOffscreen.ValueOrDefault);
        }
        catch (COMException)
        {
            return ("", ControlType.Unknown, default, true); // The page changed while it was being read.
        }
    }
}

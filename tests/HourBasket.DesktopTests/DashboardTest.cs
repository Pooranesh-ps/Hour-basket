using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using HourBasket.Database;

namespace HourBasket.DesktopTests;

/// <summary>A test that opens the real dashboard.</summary>
public abstract class DashboardTest : DesktopTest
{
    private protected static void Select(Window window, string page) =>
        window.FindFirstDescendant(c => c.ByControlType(ControlType.ListItem).And(c.ByName(page)))!
            .Patterns.SelectionItem.Pattern.Select();

    private protected static Task<AutomationElement> WaitForTextAsync(Window window, string text) => FindAsync(window, text);

    private protected static Task<AutomationElement> FindAsync(Window window, string name, ControlType? type = null) =>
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

    private protected static Task<AutomationElement> FindByIdAsync(Window window, string id) =>
        Installation.WaitForAsync(
            () => Task.FromResult(window.FindFirstDescendant(c => c.ByAutomationId(id))), id, seconds: 20)!;

    private protected static async Task CaptureAsync(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("HOURBASKET_RESULTS") is { } results)
        {
            await Desktop.BringToFrontAsync(window);
            Capture.Element(window).ToFile(Path.Combine(results, $"{name}.png"));
        }
    }

    private protected async Task<Window> OpenAsync(bool sample, AppTheme theme, bool isPaused = false)
    {
        using (var database = _installation.OpenDatabase())
        {
            database.SaveSettings(new UserSettings { Theme = theme, IsPaused = isPaused, IsIntroduced = true });
            if (sample)
            {
                SampleData.Fill(database, DateTime.Now);
            }
        }

        await DismissNotificationsAsync();
        return await WaitForDashboardAsync(_installation.Start("HourBasket.exe"));
    }

    private protected Task<Window> WaitForDashboardAsync(Process app) =>
        Desktop.WaitForWindowAsync(
            _automation,
            w =>
            {
                Assert.False(app.HasExited, $"The dashboard closed by itself{(app.HasExited ? $" with code {app.ExitCode:X8}" : "")}.");
                return w.Properties.ProcessId.Value == app.Id && w.Name == "HourBasket";
            },
            "the dashboard");

    /// <summary>Notifications from Windows and other programs cover part of the screen.</summary>
    private protected async Task DismissNotificationsAsync()
    {
        foreach (var popup in _automation.GetDesktop().FindAllChildren(c => c.ByName("New notification")))
        {
            var parts = popup.FindAllDescendants();
            Console.WriteLine($"Measured a notification: {string.Join(" | ", parts.Select(p => $"{p.Properties.Name.ValueOrDefault} ({p.Properties.AutomationId.ValueOrDefault})"))}");
            parts.FirstOrDefault(p => p.Properties.AutomationId.ValueOrDefault == "DismissButton")?.AsButton().Invoke();
            await Task.Delay(1000, TestContext.Current.CancellationToken);
        }
    }
}

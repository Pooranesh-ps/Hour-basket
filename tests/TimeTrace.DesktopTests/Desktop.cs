using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.UIA3;

namespace TimeTrace.DesktopTests;

/// <summary>Acts like a person at the computer: brings windows to the front and moves the mouse.</summary>
internal static class Desktop
{
    /// <summary>Clicks nothing, but counts as input.</summary>
    public static void Touch() => Mouse.MoveBy(Random.Shared.Next(2) == 0 ? 3 : -3, 0);

    public static async Task BringToFrontAsync(Window window)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            window.SetForeground();
            Touch();
            await Task.Delay(100);
            if (GetForegroundWindow() == window.Properties.NativeWindowHandle.Value)
            {
                return;
            }
        }

        Assert.Fail($"\"{window.Name}\" did not come to the front.");
    }

    /// <summary>Stays in the current window, moving the mouse now and then.</summary>
    public static async Task UseAsync(TimeSpan time)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < time)
        {
            Touch();
            await Task.Delay(250);
        }
    }

    /// <summary>Finds a top-level window by the start of its title or its process.</summary>
    public static Task<Window> WaitForWindowAsync(UIA3Automation automation, Func<Window, bool> matches, string what) =>
        Installation.WaitForAsync(
            () => Task.FromResult(automation.GetDesktop().FindAllChildren()
                .Select(element => element.AsWindow())
                .FirstOrDefault(window => IsMatch(window, matches))),
            what);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private static bool IsMatch(Window window, Func<Window, bool> matches)
    {
        try
        {
            return matches(window);
        }
        catch (Exception exception) when (exception is COMException or FlaUI.Core.Exceptions.PropertyNotSupportedException)
        {
            return false; // The window closed while it was being read.
        }
    }
}

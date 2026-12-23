using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace HourBasket.DesktopTests;

/// <summary>Acts like a person at the computer: brings windows to the front and moves the mouse.</summary>
internal static class Desktop
{
    /// <summary>Moves the mouse slightly, as real input. Only setting its position would not count as activity.</summary>
    public static void Touch()
    {
        var input = new Input { Type = 0, X = Random.Shared.Next(2) == 0 ? 2 : -2, Flags = 1 };
        Assert.Equal(1u, SendInput(1, [input], Marshal.SizeOf<Input>()));
    }

    public static async Task BringToFrontAsync(Window window)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            // Windows 11 can open its search over everything on a new account.
            if (FrontTitle == "Search")
            {
                Keyboard.Type(VirtualKeyShort.ESCAPE);
                await Task.Delay(500);
            }

            // Windows lets a program change the front window only right after input.
            Touch();
            window.SetForeground();
            await Task.Delay(100);
            if (GetForegroundWindow() == window.Properties.NativeWindowHandle.Value)
            {
                return;
            }
        }

        Assert.Fail($"\"{window.Name}\" did not come to the front. \"{GetTitle(GetForegroundWindow())}\" is there.");
    }

    /// <summary>Stays in the current window, moving the mouse now and then.</summary>
    public static async Task UseAsync(TimeSpan time)
    {
        var clock = Stopwatch.StartNew();
        var last = "";
        while (clock.Elapsed < time)
        {
            Touch();
            if (GetTitle(GetForegroundWindow()) is var title && title != last)
            {
                Console.WriteLine($"Actual front window {DateTimeOffset.UtcNow:mm:ss.f}: {last = title}");
            }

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

    /// <summary>Changes the main display's scaling, as Windows' display settings do.</summary>
    /// <param name="steps">Steps from the recommended scaling: 100, 125, 150, 175 and so on.</param>
    public static void SetScaleSteps(int steps) =>
        Assert.True(SystemParametersInfo(SetLogicalDpiOverride, steps, 0, 1), $"Windows refused scaling step {steps}.");

    public static string FrontTitle => GetTitle(GetForegroundWindow());

    /// <summary>The menu that is open anywhere on the desktop, or 0. Windows gives every menu this class.</summary>
    public static nint FindOpenMenu() => FindWindow("#32768", null);

    private const uint SetLogicalDpiOverride = 0x9F;

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, int value, nint data, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string? className, string? title);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, char[] text, int length);

    private static string GetTitle(nint window)
    {
        var text = new char[200];
        return new string(text, 0, GetWindowText(window, text, text.Length));
    }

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

    /// <summary>The Win32 INPUT structure for a mouse.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)]
        public int Type;

        [FieldOffset(8)]
        public int X;

        [FieldOffset(12)]
        public int Y;

        [FieldOffset(16)]
        public uint Data;

        [FieldOffset(20)]
        public uint Flags;

        [FieldOffset(24)]
        public uint Time;

        [FieldOffset(32)]
        public nint ExtraInfo;
    }
}

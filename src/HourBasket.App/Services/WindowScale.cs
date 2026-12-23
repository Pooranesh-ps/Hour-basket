using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace HourBasket.App.Services;

/// <summary>Window sizes are set in physical pixels, so they depend on the display's scale.</summary>
internal static partial class WindowScale
{
    public static double Get(Window window) => GetDpiForWindow(WindowNative.GetWindowHandle(window)) / 96.0;

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);
}

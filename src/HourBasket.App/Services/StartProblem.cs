using System.Runtime.InteropServices;
using HourBasket.Core;

namespace HourBasket.App.Services;

/// <summary>Explains why the dashboard can't open. It uses a plain Windows message, because there is no window yet.</summary>
internal static partial class StartProblem
{
    private const uint ErrorIcon = 0x10;

    public static void Show(AppPaths paths, Exception exception) => MessageBox(
        0,
        $"HourBasket could not open your history.\n\n{exception.Message}\n\n"
            + $"Nothing was deleted. Your history is in:\n{paths.DataFolder}",
        "HourBasket",
        ErrorIcon);

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);
}

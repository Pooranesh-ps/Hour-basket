using Microsoft.Win32;

namespace TimeTrace.App.Services;

/// <summary>Starts the tracker when this user signs in, through the usual per-user registry key.</summary>
public static class StartupSetting
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TimeTrace";

    private static string Command => $"\"{Path.Combine(AppContext.BaseDirectory, "TimeTrace.Tracker.exe")}\"";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
            return string.Equals(key?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }

        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
            if (value)
            {
                key.SetValue(ValueName, Command);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
    }
}

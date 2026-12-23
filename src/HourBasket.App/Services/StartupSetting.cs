using HourBasket.Core;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace HourBasket.App.Services;

/// <summary>
/// Starts the tracker when this user signs in: through the usual per-user registry key, or through
/// the task in the manifest when HourBasket runs from a package, whose registry Windows does not read.
/// </summary>
public static class StartupSetting
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "HourBasket";
    private const string TaskName = "Tracker";

    private static string Command => $"\"{Path.Combine(AppContext.BaseDirectory, "HourBasket.Tracker.exe")}\"";

    public static async Task<bool> IsEnabledAsync()
    {
        if (PackageIdentity.FamilyName is not null)
        {
            return (await StartupTask.GetAsync(TaskName)).State
                is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        }

        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return string.Equals(key?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Windows can refuse for a package, if the user turned it off in Task Manager.</summary>
    public static async Task SetEnabledAsync(bool isEnabled)
    {
        if (PackageIdentity.FamilyName is not null)
        {
            var task = await StartupTask.GetAsync(TaskName);
            if (isEnabled)
            {
                await task.RequestEnableAsync();
            }
            else
            {
                task.Disable();
            }

            return;
        }

        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        if (isEnabled)
        {
            key.SetValue(ValueName, Command);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}

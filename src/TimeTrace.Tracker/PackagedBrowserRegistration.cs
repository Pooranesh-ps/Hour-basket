using System.Text.Json;
using Microsoft.Win32;
using TimeTrace.Core;

namespace TimeTrace.Tracker;

/// <summary>
/// Tells browsers where the browser host is when TimeTrace runs from a package, which has no
/// installer to do it. Whether browsers can see this depends on the package's capabilities.
/// </summary>
internal static class PackagedBrowserRegistration
{
    private const string HostName = "com.timetrace.host";
    private const string HostProgram = "TimeTrace.BrowserHost.exe";

    private static readonly (string Key, string Manifest)[] Browsers =
    [
        (@"Software\Google\Chrome", "chromium"),
        (@"Software\Microsoft\Edge", "chromium"),
        (@"Software\BraveSoftware\Brave-Browser", "chromium"),
        (@"Software\Chromium", "chromium"),
        (@"Software\Mozilla", "firefox"),
    ];

    public static void Apply()
    {
        if (PackageIdentity.FamilyName is not { } package)
        {
            return;
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        // Programs in a package can only be started from outside through their alias, and only this
        // folder of a package's data has the same path inside and outside.
        var alias = Path.Combine(local, "Microsoft", "WindowsApps", package, HostProgram);
        var folder = Path.Combine(local, "Packages", package, "LocalState");
        foreach (var (key, name) in Browsers)
        {
            var manifest = Path.Combine(folder, $"native-host-{name}.json");
            var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, $"native-host-{name}.json"));
            File.WriteAllText(manifest, text.Replace(
                $"\"{HostProgram}\"", $"\"{JsonEncodedText.Encode(alias)}\"", StringComparison.Ordinal));
            using var registration = Registry.CurrentUser.CreateSubKey($@"{key}\NativeMessagingHosts\{HostName}");
            registration.SetValue(null, manifest);
        }
    }
}

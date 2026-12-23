using System.Security.Cryptography;
using System.Text;

namespace TimeTrace.Core;

/// <summary>Where TimeTrace keeps its data, shared by the tracker, the dashboard and the browser host.</summary>
public sealed class AppPaths
{
    /// <summary>Overrides the data folder, so tests never touch real history.</summary>
    public const string DataFolderVariable = "TIMETRACE_DATA";

    public AppPaths(string dataFolder)
    {
        DataFolder = Path.GetFullPath(dataFolder);

        // Pipe names are shared by everyone on the computer. The folder is different for each user.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(DataFolder.ToUpperInvariant()));
        PipeName = $"TimeTrace-{Convert.ToHexString(hash, 0, 8)}";
    }

    public string DataFolder { get; }

    public string DatabasePath => Path.Combine(DataFolder, "timetrace.db");

    public string LogPath => Path.Combine(DataFolder, "tracker.log");

    public string DashboardLogPath => Path.Combine(DataFolder, "dashboard.log");

    public string PipeName { get; }

    /// <summary>Held by the tracker while it runs, so there is only one for each data folder.</summary>
    public string MutexName => $@"Local\{PipeName}";

    public static AppPaths ForCurrentUser()
    {
        if (Environment.GetEnvironmentVariable(DataFolderVariable) is { } folder && !string.IsNullOrWhiteSpace(folder))
        {
            return new AppPaths(folder);
        }

        // Windows gives each package a folder and deletes it with the package. Elsewhere under AppData
        // a package would open an installed version's database, but keep its log file separately.
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new AppPaths(PackageIdentity.FamilyName is { } package
            ? Path.Combine(local, "Packages", package, "LocalState")
            : Path.Combine(local, "TimeTrace"));
    }
}

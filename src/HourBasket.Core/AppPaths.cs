using System.Security.Cryptography;
using System.Text;

namespace HourBasket.Core;

/// <summary>Where HourBasket keeps its data, shared by the tracker, the dashboard and the browser host.</summary>
public sealed class AppPaths
{
    /// <summary>Overrides the data folder, so tests never touch real history.</summary>
    public const string DataFolderVariable = "HOURBASKET_DATA";

    private const string Name = "HourBasket";
    private const string EarlierName = "TimeTrace";

    private readonly string _name;

    public AppPaths(string dataFolder)
        : this(dataFolder, Name)
    {
    }

    /// <param name="name">What the app was called when it made the folder.</param>
    public AppPaths(string dataFolder, string name)
    {
        _name = name;
        DataFolder = Path.GetFullPath(dataFolder);

        // Pipe names are shared by everyone on the computer. The folder is different for each user.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(DataFolder.ToUpperInvariant()));
        PipeName = $"{name}-{Convert.ToHexString(hash, 0, 8)}";
    }

    public string DataFolder { get; }

    public string DatabasePath => Path.Combine(DataFolder, DatabaseName);

    public string DatabaseName => _name.ToLowerInvariant() + ".db";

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

        return PackageIdentity.FamilyName is null ? Installed(Name) : Packaged(PackageIdentity.FamilyName);
    }

    /// <summary>Other places where this user's history can be, from an earlier name or another kind of installation.</summary>
    public static IReadOnlyList<AppPaths> GetEarlier() =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DataFolderVariable)) ? []
        : PackageIdentity.FamilyName is null ? [Installed(EarlierName)]
        : [Installed(Name), Installed(EarlierName)];

    private static AppPaths Installed(string name) => new(Path.Combine(LocalData, name), name);

    // Windows gives each package a folder and deletes it with the package. Elsewhere under AppData a
    // package would open an installed version's database, but keep its log file separately.
    private static AppPaths Packaged(string package) =>
        new(Path.Combine(LocalData, "Packages", package, "LocalState"));

    private static string LocalData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
}

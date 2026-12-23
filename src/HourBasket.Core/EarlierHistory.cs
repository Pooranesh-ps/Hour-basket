using HourBasket.Core.Messaging;

namespace HourBasket.Core;

/// <summary>
/// Brings along the history of an earlier version: one with the app's first name, TimeTrace, or, for
/// a package from the Microsoft Store, one from the installer.
/// </summary>
public static class EarlierHistory
{
    /// <summary>Does nothing if there already is a history here. Call this before opening the database.</summary>
    public static Task BringAsync(AppPaths paths) =>
        BringAsync(paths, AppPaths.GetEarlier(), keepOriginal: PackageIdentity.FamilyName is not null);

    /// <param name="keepOriginal">
    /// Copies instead of moves. A package only ever changes its own files, and the installed version
    /// is still there.
    /// </param>
    public static async Task BringAsync(AppPaths paths, IReadOnlyList<AppPaths> earlier, bool keepOriginal)
    {
        if (File.Exists(paths.DatabasePath)
            || earlier.FirstOrDefault(other => File.Exists(other.DatabasePath)) is not { } source)
        {
            return;
        }

        // Closing also writes the last changes from the log file to the database.
        await Shutdown.RunAsync(source).ConfigureAwait(false);
        Directory.CreateDirectory(paths.DataFolder);

        // The database comes last. If this is interrupted, the next start finishes it.
        var files = Directory.GetFiles(source.DataFolder, source.DatabaseName + "*")
            .Where(file => !file.EndsWith("-shm", StringComparison.Ordinal))
            .OrderByDescending(file => file.Length);
        foreach (var file in files)
        {
            var target = paths.DatabasePath + Path.GetFileName(file)[source.DatabaseName.Length..];
            if (!keepOriginal)
            {
                File.Move(file, target, overwrite: true);
            }
            else if (file == source.DatabasePath)
            {
                // Renaming can't be interrupted halfway, unlike copying.
                File.Copy(file, target + ".part", overwrite: true);
                File.Move(target + ".part", target);
            }
            else if (file.EndsWith("-wal", StringComparison.Ordinal))
            {
                File.Copy(file, target, overwrite: true);
            }
        }

        if (!keepOriginal)
        {
            File.Delete(source.DatabasePath + "-shm");
            File.Delete(source.LogPath);
            File.Delete(source.DashboardLogPath);
            if (!Directory.EnumerateFileSystemEntries(source.DataFolder).Any())
            {
                Directory.Delete(source.DataFolder);
            }
        }
    }
}

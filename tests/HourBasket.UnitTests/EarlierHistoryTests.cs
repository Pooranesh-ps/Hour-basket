using HourBasket.Core;
using HourBasket.Database;

namespace HourBasket.UnitTests;

public sealed class EarlierHistoryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("hourbasket-earlier-").FullName;
    private readonly AppPaths _earlier;
    private readonly AppPaths _paths;

    public EarlierHistoryTests()
    {
        _earlier = new AppPaths(Path.Combine(_folder, "TimeTrace"), "TimeTrace");
        _paths = new AppPaths(Path.Combine(_folder, "HourBasket"));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_history_comes_along(bool keepOriginal)
    {
        Save(_earlier, "code");
        await File.WriteAllTextAsync(_earlier.LogPath, "", TestContext.Current.CancellationToken);
        Assert.EndsWith("timetrace.db", _earlier.DatabasePath, StringComparison.Ordinal);

        await EarlierHistory.BringAsync(_paths, [_earlier], keepOriginal);

        Assert.Equal(["code"], Read(_paths));
        Assert.Equal(keepOriginal, Directory.Exists(_earlier.DataFolder));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Changes_that_are_only_in_the_log_file_come_along(bool keepOriginal)
    {
        // Copies the files of an open database, which is what a computer that lost power has.
        var running = new AppPaths(Path.Combine(_folder, "running"), "TimeTrace");
        Directory.CreateDirectory(running.DataFolder);
        using (var database = new UsageDatabase(running.DatabasePath))
        {
            Save(database, "code");
            Directory.CreateDirectory(_earlier.DataFolder);
            foreach (var file in Directory.GetFiles(running.DataFolder))
            {
                File.Copy(file, Path.Combine(_earlier.DataFolder, Path.GetFileName(file)));
            }
        }

        Assert.True(new FileInfo(_earlier.DatabasePath + "-wal").Length > 0);

        await EarlierHistory.BringAsync(_paths, [_earlier], keepOriginal);

        Assert.Equal(["code"], Read(_paths));
    }

    [Fact]
    public async Task An_existing_history_is_never_replaced()
    {
        Save(_earlier, "code");
        Save(_paths, "chrome");

        await EarlierHistory.BringAsync(_paths, [_earlier], keepOriginal: false);

        Assert.Equal(["chrome"], Read(_paths));
        Assert.Equal(["code"], Read(_earlier));
    }

    [Fact]
    public async Task Files_of_the_user_stay_where_they_are()
    {
        Save(_earlier, "code");
        var export = Path.Combine(_earlier.DataFolder, "my export.csv");
        await File.WriteAllTextAsync(export, "", TestContext.Current.CancellationToken);

        await EarlierHistory.BringAsync(_paths, [_earlier], keepOriginal: false);

        Assert.Equal([export], Directory.GetFiles(_earlier.DataFolder));
    }

    private static void Save(AppPaths paths, string app)
    {
        Directory.CreateDirectory(paths.DataFolder);
        using var database = new UsageDatabase(paths.DatabasePath);
        Save(database, app);
    }

    private static void Save(UsageDatabase database, string app)
    {
        var start = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        database.Save(new SessionBatch(
            [new UsageSession(Guid.NewGuid(), new AppIdentity(app, app, null), start, start.AddMinutes(5))], [], []));
    }

    private static IEnumerable<string> Read(AppPaths paths)
    {
        using var database = new UsageDatabase(paths.DatabasePath);
        return [.. database.GetKnownApps().Select(app => app.ProcessName)];
    }
}

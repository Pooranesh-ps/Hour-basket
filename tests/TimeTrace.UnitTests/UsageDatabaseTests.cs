using TimeTrace.Core;
using TimeTrace.Database;

namespace TimeTrace.UnitTests;

public sealed class UsageDatabaseTests : IDisposable
{
    private static readonly DateTimeOffset Midnight = new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);
    private static readonly AppIdentity Brave = new("brave", "Brave Browser", @"C:\Apps\brave.exe");
    private static readonly AppIdentity Code = new("Code", "Visual Studio Code", null);

    private readonly string _folder = Directory.CreateTempSubdirectory("timetrace-tests-").FullName;

    private string DatabasePath => Path.Combine(_folder, "test.db");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Sessions_survive_reopening_the_database()
    {
        using (var database = new UsageDatabase(DatabasePath))
        {
            database.Save([Session(Brave, 0, 60), Session(Code, 60, 90), Session(Brave, 90, 120)]);
        }

        using var reopened = new UsageDatabase(DatabasePath);
        Assert.Equal(
            [
                new AppUsage("brave", "Brave Browser", TimeSpan.FromMinutes(90)),
                new AppUsage("Code", "Visual Studio Code", TimeSpan.FromMinutes(30)),
            ],
            reopened.GetUsage(Midnight, Midnight.AddDays(1)));
    }

    [Fact]
    public void Saving_a_session_again_extends_it_instead_of_adding_a_copy()
    {
        using var database = new UsageDatabase(DatabasePath);
        var session = Session(Brave, 0, 10);

        database.Save([session]);
        database.Save([session with { End = Midnight.AddMinutes(25) }]);

        var usage = Assert.Single(database.GetUsage(Midnight, Midnight.AddDays(1)));
        Assert.Equal(TimeSpan.FromMinutes(25), usage.Duration);
    }

    [Fact]
    public void A_saved_session_that_turns_out_empty_is_removed()
    {
        using var database = new UsageDatabase(DatabasePath);
        var session = Session(Brave, 0, 10);

        database.Save([session]);
        database.Save([session with { End = session.Start }]);

        Assert.Empty(database.GetUsage(Midnight, Midnight.AddDays(1)));
    }

    [Fact]
    public void A_session_over_midnight_is_shared_between_both_days()
    {
        using var database = new UsageDatabase(DatabasePath);
        database.Save([Session(Brave, -20, 45)]);

        var before = Assert.Single(database.GetUsage(Midnight.AddDays(-1), Midnight));
        var after = Assert.Single(database.GetUsage(Midnight, Midnight.AddDays(1)));

        Assert.Equal(TimeSpan.FromMinutes(20), before.Duration);
        Assert.Equal(TimeSpan.FromMinutes(45), after.Duration);
    }

    private static UsageSession Session(AppIdentity app, int fromMinute, int toMinute) =>
        new(Guid.NewGuid(), app, Midnight.AddMinutes(fromMinute), Midnight.AddMinutes(toMinute));
}

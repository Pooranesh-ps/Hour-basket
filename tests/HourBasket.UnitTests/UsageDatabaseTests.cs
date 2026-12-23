using HourBasket.Core;
using HourBasket.Database;
using Microsoft.Data.Sqlite;

namespace HourBasket.UnitTests;

public sealed class UsageDatabaseTests : IDisposable
{
    private static readonly DateTimeOffset Midnight = new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeRange Day = new(Midnight, Midnight.AddDays(1));
    private static readonly AppIdentity Brave = new("brave", "Brave Browser", @"C:\Apps\brave.exe");
    private static readonly AppIdentity Code = new("Code", "Visual Studio Code", null);

    private readonly string _folder = Directory.CreateTempSubdirectory("hourbasket-tests-").FullName;

    private string DatabasePath => Path.Combine(_folder, "test.db");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Sessions_survive_reopening_the_database()
    {
        using (var database = new UsageDatabase(DatabasePath))
        {
            Save(database, App(Brave, 0, 60), App(Code, 60, 90), App(Brave, 90, 120));
        }

        using var reopened = new UsageDatabase(DatabasePath);
        Assert.Equal(
            [
                new AppUsage(Brave, TimeSpan.FromMinutes(90)),
                new AppUsage(Code, TimeSpan.FromMinutes(30)),
            ],
            reopened.GetApps(Day));
    }

    [Fact]
    public void Daily_limits_count_an_app_and_a_website_with_its_subdomains()
    {
        using var database = new UsageDatabase(DatabasePath);
        var session = App(Brave, 0, 60);
        database.Save(new SessionBatch(
            [session, App(Code, 60, 90)],
            [Visit(session, "youtube.com", 0, 10), Visit(session, "m.youtube.com", 10, 15), Visit(session, "notyoutube.com", 15, 60)],
            []));
        database.SetAppDailyLimit("BRAVE", TimeSpan.FromMinutes(90));
        database.SetDomainDailyLimit("youtube.com", TimeSpan.FromMinutes(30));
        database.SetDomainDailyLimit("never-visited.example", TimeSpan.FromMinutes(15));

        var limits = database.LoadTrackingOptions().DailyLimits;
        Assert.Equal(["Brave Browser", "never-visited.example", "youtube.com"], limits.Select(limit => limit.Name));
        Assert.Equal([60, 0, 15], limits.Select(limit => database.GetUsed(limit, Day).TotalMinutes));

        database.ClearHistory();
        Assert.Equal(limits, database.GetDailyLimits());

        database.SetDomainDailyLimit("youtube.com", null);
        Assert.Equal(2, database.GetDailyLimits().Count);
    }

    [Fact]
    public void Saving_a_session_again_extends_it_instead_of_adding_a_copy()
    {
        using var database = new UsageDatabase(DatabasePath);
        var session = App(Brave, 0, 10);

        Save(database, session);
        Save(database, session with { End = Midnight.AddMinutes(25) });

        Assert.Equal(TimeSpan.FromMinutes(25), Assert.Single(database.GetApps(Day)).Duration);
    }

    [Fact]
    public void A_saved_session_that_turns_out_empty_is_removed()
    {
        using var database = new UsageDatabase(DatabasePath);
        var session = App(Brave, 0, 10);
        var visit = Visit(session, "github.com", 0, 10);
        database.Save(new SessionBatch([session], [visit], []));

        database.Save(new SessionBatch(
            [session with { End = session.Start }], [visit with { End = visit.Start }], []));

        Assert.Empty(database.GetApps(Day));
        Assert.Empty(database.GetWebsites(Day));
    }

    [Fact]
    public void A_session_over_midnight_is_shared_between_both_days()
    {
        using var database = new UsageDatabase(DatabasePath);
        var session = App(Brave, -20, 45);
        database.Save(new SessionBatch([session], [Visit(session, "github.com", -10, 45)], []));

        var before = database.GetTotals(new TimeRange(Midnight.AddDays(-1), Midnight));
        var after = database.GetTotals(Day);

        Assert.Equal(new UsageTotals(TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(10), TimeSpan.Zero), before);
        Assert.Equal(new UsageTotals(TimeSpan.FromMinutes(45), TimeSpan.FromMinutes(45), TimeSpan.Zero), after);
    }

    [Fact]
    public void Websites_never_add_to_total_time()
    {
        using var database = new UsageDatabase(DatabasePath);
        var browser = App(Brave, 0, 120);
        database.Save(new SessionBatch(
            [browser],
            [
                Visit(browser, "youtube.com", 0, 60),
                Visit(browser, "github.com", 60, 100),
                Visit(browser, "reddit.com", 100, 120),
            ],
            [new IdleSession(Guid.NewGuid(), Midnight.AddMinutes(120), Midnight.AddMinutes(150))]));

        Assert.Equal(
            new UsageTotals(TimeSpan.FromMinutes(120), TimeSpan.FromMinutes(120), TimeSpan.FromMinutes(30)),
            database.GetTotals(Day));
        Assert.Equal(TimeSpan.FromMinutes(120), Assert.Single(database.GetApps(Day)).Duration);
        Assert.Equal(
            [("youtube.com", 60.0), ("github.com", 40), ("reddit.com", 20)],
            database.GetWebsites(Day).Select(site => (site.Domain, site.Duration.TotalMinutes)));
        Assert.All(database.GetWebsites(Day), site => Assert.Equal(Brave, site.Browser));
    }

    [Fact]
    public void The_timeline_nests_websites_in_their_session()
    {
        using var database = new UsageDatabase(DatabasePath);
        var browser = App(Brave, 10, 40);
        database.Save(new SessionBatch(
            [App(Code, 0, 10), browser],
            [Visit(browser, "youtube.com", 10, 25), Visit(browser, "github.com", 25, 40)],
            []));

        var timeline = database.GetTimeline(Day);

        Assert.Equal([Code, Brave], timeline.Select(entry => entry.App));
        Assert.Empty(timeline[0].Websites);
        Assert.Equal(["youtube.com", "github.com"], timeline[1].Websites.Select(site => site.Domain));
    }

    [Fact]
    public void Clearing_history_keeps_settings_and_exclusions()
    {
        using var database = new UsageDatabase(DatabasePath);
        var session = App(Brave, 0, 10);
        database.Save(new SessionBatch([session, App(Code, 10, 20)], [Visit(session, "github.com", 0, 10)], []));
        database.SaveSettings(new UserSettings { Theme = AppTheme.Dark });
        database.SetAppExcluded("Code", true);
        database.SetDomainExcluded("example.com", true);

        database.ClearHistory();

        Assert.Equal(new UsageTotals(TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero), database.GetTotals(Day));
        Assert.Equal([Code], database.GetKnownApps());
        Assert.Equal(AppTheme.Dark, database.LoadSettings().Theme);
        Assert.Equal(["example.com"], database.GetExcludedDomains());
    }

    [Fact]
    public void Cleared_history_is_gone_from_the_file()
    {
        using (var database = new UsageDatabase(DatabasePath))
        {
            var session = App(Brave, 0, 10);
            database.Save(new SessionBatch([session], [Visit(session, "very-private.example", 0, 10)], []));
            database.ClearHistory();
        }

        foreach (var file in Directory.GetFiles(_folder))
        {
            Assert.DoesNotContain("very-private", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Settings_and_exclusions_reach_the_tracker()
    {
        using (var database = new UsageDatabase(DatabasePath))
        {
            Save(database, App(Code, 0, 10));
            database.SaveSettings(new UserSettings
            {
                IdleThreshold = TimeSpan.FromMinutes(5),
                CountVideoAsActive = false,
                IsPaused = true,
            });
            database.SetAppExcluded("code", true);
            database.SetDomainExcluded("example.com", true);
        }

        using var reopened = new UsageDatabase(DatabasePath);
        var options = reopened.LoadTrackingOptions();
        Assert.Equal(TimeSpan.FromMinutes(5), options.IdleThreshold);
        Assert.False(options.CountVideoAsActive);
        Assert.True(options.IsPaused);
        Assert.Contains("CODE", options.ExcludedProcesses);
        Assert.Contains("example.com", options.ExcludedDomains);
    }

    [Fact]
    public void A_damaged_database_is_kept_aside_and_replaced()
    {
        File.WriteAllText(DatabasePath, new string('x', 5000));

        var (database, copy) = UsageDatabase.OpenOrRecover(DatabasePath, Midnight);
        using (database)
        {
            Save(database, App(Brave, 0, 10));
            Assert.Single(database.GetApps(Day));
        }

        Assert.NotNull(copy);
        Assert.Equal(5000, new FileInfo(copy).Length);
    }

    [Fact]
    public void The_log_of_a_damaged_database_is_kept_with_it()
    {
        File.WriteAllText(DatabasePath, new string('x', 5000));
        File.WriteAllText(DatabasePath + "-wal", "newest changes");

        var (database, copy) = UsageDatabase.OpenOrRecover(DatabasePath, Midnight);
        database.Dispose();

        Assert.Equal("newest changes", File.ReadAllText(copy + "-wal"));

        using var again = new UsageDatabase(DatabasePath);
        again.ClearHistory();
        Assert.False(File.Exists(copy));
        Assert.False(File.Exists(copy + "-wal"));
    }

    [Fact]
    public void An_older_database_is_copied_before_it_is_upgraded()
    {
        // The tables of version 1.
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE applications (
                    id INTEGER PRIMARY KEY, process_name TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    display_name TEXT NOT NULL, executable_path TEXT);
                CREATE TABLE usage_sessions (
                    id TEXT PRIMARY KEY, application_id INTEGER NOT NULL REFERENCES applications (id) ON DELETE CASCADE,
                    start_utc_ms INTEGER NOT NULL, end_utc_ms INTEGER NOT NULL) WITHOUT ROWID;
                CREATE INDEX ix_usage_sessions_end ON usage_sessions (end_utc_ms, start_utc_ms, application_id);
                CREATE INDEX ix_usage_sessions_application ON usage_sessions (application_id);
                INSERT INTO applications VALUES (1, 'brave', 'Brave', NULL);
                PRAGMA user_version = 1;
                """;
            command.ExecuteNonQuery();
        }

        using (var database = new UsageDatabase(DatabasePath))
        {
            Assert.Equal("Brave", Assert.Single(database.GetKnownApps()).DisplayName);
        }

        using var copy = new SqliteConnection($"Data Source={DatabasePath}.before-upgrade-1;Pooling=False");
        copy.Open();
        using var check = copy.CreateCommand();
        check.CommandText = "SELECT user_version || ' ' || (SELECT display_name FROM applications) FROM pragma_user_version";
        Assert.Equal("1 Brave", check.ExecuteScalar());
        Assert.False(File.Exists($"{DatabasePath}.before-upgrade-1.tmp"));
    }

    [Fact]
    public void A_healthy_database_is_not_replaced()
    {
        UsageDatabase.OpenOrRecover(DatabasePath, Midnight).Database.Dispose();

        var (database, copy) = UsageDatabase.OpenOrRecover(DatabasePath, Midnight);
        database.Dispose();

        Assert.Null(copy);
    }

    [Fact]
    public void A_database_from_a_newer_version_is_refused_and_untouched()
    {
        new UsageDatabase(DatabasePath).Dispose();
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            using var command = new SqliteCommand("PRAGMA user_version = 999", connection);
            command.ExecuteNonQuery();
        }

        Assert.Throws<InvalidOperationException>(() => UsageDatabase.OpenOrRecover(DatabasePath, Midnight));
        Assert.True(File.Exists(DatabasePath));
    }

    [Fact]
    public void The_dashboard_can_read_while_the_tracker_writes()
    {
        using var tracker = new UsageDatabase(DatabasePath);
        using var dashboard = new UsageDatabase(DatabasePath);

        Save(tracker, App(Brave, 0, 10));

        Assert.Single(dashboard.GetApps(Day));
    }

    private static void Save(UsageDatabase database, params UsageSession[] sessions) =>
        database.Save(new SessionBatch(sessions, [], []));

    private static UsageSession App(AppIdentity app, int fromMinute, int toMinute) =>
        new(Guid.NewGuid(), app, Midnight.AddMinutes(fromMinute), Midnight.AddMinutes(toMinute));

    private static WebsiteSession Visit(UsageSession browser, string domain, int fromMinute, int toMinute) =>
        new(Guid.NewGuid(), browser.Id, domain, Midnight.AddMinutes(fromMinute), Midnight.AddMinutes(toMinute));
}

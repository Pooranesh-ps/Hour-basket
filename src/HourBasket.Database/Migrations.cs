using Microsoft.Data.Sqlite;

namespace HourBasket.Database;

/// <summary>
/// Upgrades the database one step at a time. SQLite's user_version records how many steps have run.
/// Never edit a released step; add a new one.
/// </summary>
internal static class Migrations
{
    private static readonly string[] Steps =
    [
        """
        CREATE TABLE applications (
            id              INTEGER PRIMARY KEY,
            process_name    TEXT NOT NULL UNIQUE COLLATE NOCASE,
            display_name    TEXT NOT NULL,
            executable_path TEXT
        );

        CREATE TABLE usage_sessions (
            id             TEXT PRIMARY KEY,
            application_id INTEGER NOT NULL REFERENCES applications (id) ON DELETE CASCADE,
            start_utc_ms   INTEGER NOT NULL,
            end_utc_ms     INTEGER NOT NULL,
            CHECK (end_utc_ms > start_utc_ms)
        ) WITHOUT ROWID;

        CREATE INDEX ix_usage_sessions_end ON usage_sessions (end_utc_ms, start_utc_ms, application_id);
        CREATE INDEX ix_usage_sessions_application ON usage_sessions (application_id);
        """,
        """
        ALTER TABLE applications ADD COLUMN is_excluded INTEGER NOT NULL DEFAULT 0;

        DROP INDEX ix_usage_sessions_end;
        DROP INDEX ix_usage_sessions_application;
        CREATE INDEX ix_usage_sessions_start ON usage_sessions (start_utc_ms, end_utc_ms, application_id);
        CREATE INDEX ix_usage_sessions_application ON usage_sessions (application_id, end_utc_ms);

        CREATE TABLE websites (
            id          INTEGER PRIMARY KEY,
            domain      TEXT NOT NULL UNIQUE,
            is_excluded INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE website_sessions (
            id               TEXT PRIMARY KEY,
            usage_session_id TEXT NOT NULL REFERENCES usage_sessions (id) ON DELETE CASCADE,
            website_id       INTEGER NOT NULL REFERENCES websites (id) ON DELETE CASCADE,
            start_utc_ms     INTEGER NOT NULL,
            end_utc_ms       INTEGER NOT NULL,
            CHECK (end_utc_ms > start_utc_ms)
        ) WITHOUT ROWID;

        CREATE INDEX ix_website_sessions_start
            ON website_sessions (start_utc_ms, end_utc_ms, website_id, usage_session_id);
        CREATE INDEX ix_website_sessions_website ON website_sessions (website_id, end_utc_ms);
        CREATE INDEX ix_website_sessions_usage ON website_sessions (usage_session_id);

        CREATE TABLE idle_sessions (
            id           TEXT PRIMARY KEY,
            start_utc_ms INTEGER NOT NULL,
            end_utc_ms   INTEGER NOT NULL,
            CHECK (end_utc_ms > start_utc_ms)
        ) WITHOUT ROWID;

        CREATE INDEX ix_idle_sessions_start ON idle_sessions (start_utc_ms, end_utc_ms);

        CREATE TABLE settings (
            key   TEXT PRIMARY KEY,
            value TEXT NOT NULL
        ) WITHOUT ROWID;
        """,
        """
        ALTER TABLE applications ADD COLUMN daily_limit_minutes INTEGER;
        ALTER TABLE websites ADD COLUMN daily_limit_minutes INTEGER;
        """,
    ];

    /// <summary>Applies the missing steps. An existing database is copied first, next to the original.</summary>
    public static void Apply(SqliteConnection connection, string path)
    {
        BackUp(connection, path);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = "PRAGMA user_version";
        var version = (long)command.ExecuteScalar()!;
        if (version > Steps.Length)
        {
            throw new InvalidOperationException(
                "This database was created by a newer version of HourBasket.");
        }

        for (var step = (int)version; step < Steps.Length; step++)
        {
            command.CommandText = $"{Steps[step]} PRAGMA user_version = {step + 1};";
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static void BackUp(SqliteConnection connection, string path)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        var version = (long)command.ExecuteScalar()!;
        var copy = $"{path}.before-upgrade-{version}";
        if (version == 0 || version >= Steps.Length || File.Exists(copy))
        {
            return;
        }

        // Written under another name first, so that a half-written copy is never mistaken for a whole one.
        File.Delete($"{copy}.tmp");
        command.CommandText = "VACUUM INTO $copy";
        command.Parameters.AddWithValue("$copy", $"{copy}.tmp");
        command.ExecuteNonQuery();
        File.Move($"{copy}.tmp", copy);
    }
}

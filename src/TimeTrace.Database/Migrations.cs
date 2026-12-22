using Microsoft.Data.Sqlite;

namespace TimeTrace.Database;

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
    ];

    public static void Apply(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = "PRAGMA user_version";
        var version = (long)command.ExecuteScalar()!;
        if (version > Steps.Length)
        {
            throw new InvalidOperationException(
                "This database was created by a newer version of TimeTrace.");
        }

        for (var step = (int)version; step < Steps.Length; step++)
        {
            command.CommandText = $"{Steps[step]} PRAGMA user_version = {step + 1};";
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}

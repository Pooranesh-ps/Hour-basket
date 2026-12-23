using HourBasket.Core;
using Microsoft.Data.Sqlite;

namespace HourBasket.Database;

/// <summary>
/// Stores sessions and settings in a local SQLite file. Several processes can open the same file,
/// but one instance must not be used from several threads at once.
/// </summary>
public sealed partial class UsageDatabase : ISessionStore, IDisposable
{
    private readonly SqliteConnection _connection;

    public UsageDatabase(string path)
    {
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            Pooling = false,
        }.ToString());

        try
        {
            _connection.Open();

            // Write-ahead logging lets the dashboard read while the tracker writes, with fewer disk syncs.
            Execute("PRAGMA journal_mode = WAL; PRAGMA synchronous = NORMAL;");
            Migrations.Apply(_connection, path);
        }
        catch
        {
            _connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Opens the database, and starts a new one if the file is damaged. The damaged file is kept
    /// next to it so nothing is destroyed.
    /// </summary>
    /// <returns>The database, and where a damaged file was moved to, or null.</returns>
    public static (UsageDatabase Database, string? DamagedCopy) OpenOrRecover(string path, DateTimeOffset now)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        UsageDatabase? database = null;
        try
        {
            // SQLite deletes the log next to a file that it does not recognise, so check that first.
            if (HasDatabaseHeader(path))
            {
                database = new UsageDatabase(path);
                if (database.IsHealthy())
                {
                    return (database, null);
                }
            }
        }
        catch (SqliteException exception) when (IsDamage(exception))
        {
            // Handled below, like a failed check.
        }

        database?.Dispose();
        var copy = $"{path}.damaged-{now.UtcDateTime:yyyyMMddHHmmss}";
        File.Move(path, copy);

        // The newest changes can still be in the log, so it stays with the damaged file.
        if (File.Exists($"{path}-wal"))
        {
            File.Move($"{path}-wal", $"{copy}-wal");
        }

        File.Delete($"{path}-shm");
        return (new UsageDatabase(path), copy);
    }

    public void Save(SessionBatch batch)
    {
        using var transaction = _connection.BeginTransaction();

        using (var command = CreateCommand(
            """
            INSERT INTO applications (process_name, display_name, executable_path)
            VALUES ($process, $display, $path)
            ON CONFLICT (process_name) DO UPDATE SET
                display_name = excluded.display_name,
                executable_path = COALESCE(excluded.executable_path, executable_path);

            INSERT INTO usage_sessions (id, application_id, start_utc_ms, end_utc_ms)
            SELECT $id, id, $start, $end FROM applications WHERE process_name = $process
            ON CONFLICT (id) DO UPDATE SET end_utc_ms = excluded.end_utc_ms;
            """,
            transaction))
        {
            foreach (var session in batch.Usage.Where(s => IsLongEnough(s.Start, s.End)))
            {
                SetInterval(command, session.Id, session.Start, session.End);
                Set(command, "$process", session.App.ProcessName);
                Set(command, "$display", session.App.DisplayName);
                Set(command, "$path", session.App.ExecutablePath);
                command.ExecuteNonQuery();
            }
        }

        using (var command = CreateCommand(
            """
            INSERT INTO websites (domain) VALUES ($domain) ON CONFLICT (domain) DO NOTHING;

            INSERT INTO website_sessions (id, usage_session_id, website_id, start_utc_ms, end_utc_ms)
            SELECT $id, $usage, id, $start, $end FROM websites WHERE domain = $domain
            ON CONFLICT (id) DO UPDATE SET end_utc_ms = excluded.end_utc_ms;
            """,
            transaction))
        {
            foreach (var session in batch.Websites.Where(s => IsLongEnough(s.Start, s.End)))
            {
                SetInterval(command, session.Id, session.Start, session.End);
                Set(command, "$usage", session.UsageSessionId.ToString());
                Set(command, "$domain", session.Domain);
                command.ExecuteNonQuery();
            }
        }

        using (var command = CreateCommand(
            """
            INSERT INTO idle_sessions (id, start_utc_ms, end_utc_ms) VALUES ($id, $start, $end)
            ON CONFLICT (id) DO UPDATE SET end_utc_ms = excluded.end_utc_ms;
            """,
            transaction))
        {
            foreach (var session in batch.Idle.Where(s => IsLongEnough(s.Start, s.End)))
            {
                SetInterval(command, session.Id, session.Start, session.End);
                command.ExecuteNonQuery();
            }
        }

        DeleteEmpty(transaction, "website_sessions", batch.Websites
            .Where(s => !IsLongEnough(s.Start, s.End)).Select(s => s.Id));
        DeleteEmpty(transaction, "usage_sessions", batch.Usage
            .Where(s => !IsLongEnough(s.Start, s.End)).Select(s => s.Id));
        DeleteEmpty(transaction, "idle_sessions", batch.Idle
            .Where(s => !IsLongEnough(s.Start, s.End)).Select(s => s.Id));

        transaction.Commit();
    }

    /// <summary>Deletes all recorded activity, also from safety copies. Settings, exclusions and limits are kept.</summary>
    public void ClearHistory()
    {
        using (var transaction = _connection.BeginTransaction())
        {
            using var command = CreateCommand(
                """
                DELETE FROM website_sessions;
                DELETE FROM usage_sessions;
                DELETE FROM idle_sessions;
                DELETE FROM websites WHERE is_excluded = 0 AND daily_limit_minutes IS NULL;
                DELETE FROM applications WHERE is_excluded = 0 AND daily_limit_minutes IS NULL;
                """,
                transaction);
            command.ExecuteNonQuery();
            transaction.Commit();
        }

        // Deleted rows can still be read from the file until it is rewritten.
        Execute("VACUUM; PRAGMA wal_checkpoint(TRUNCATE);");

        var path = _connection.DataSource;
        foreach (var kind in new[] { "damaged", "before-upgrade" })
        {
            foreach (var copy in Directory.EnumerateFiles(Path.GetDirectoryName(path)!, $"{Path.GetFileName(path)}.{kind}-*"))
            {
                File.Delete(copy);
            }
        }
    }

    public void Dispose() => _connection.Dispose();

    private static bool IsDamage(SqliteException exception) =>
        exception.SqliteErrorCode is 11 /* SQLITE_CORRUPT */ or 26 /* SQLITE_NOTADB */;

    /// <summary>A missing or empty file counts too, because SQLite starts a new database in it.</summary>
    private static bool HasDatabaseHeader(string path)
    {
        if (!File.Exists(path))
        {
            return true;
        }

        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var header = new byte[16];
        var read = file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        return read == 0 || header.AsSpan().SequenceEqual("SQLite format 3\0"u8);
    }

    // SQLite stores whole milliseconds, so compare what will be stored.
    private static bool IsLongEnough(DateTimeOffset start, DateTimeOffset end) =>
        end.ToUnixTimeMilliseconds() > start.ToUnixTimeMilliseconds();

    private static void Set(SqliteCommand command, string name, object? value)
    {
        var index = command.Parameters.IndexOf(name);
        var parameter = index >= 0 ? command.Parameters[index] : command.Parameters.Add(new SqliteParameter { ParameterName = name });
        parameter.Value = value ?? DBNull.Value;
    }

    private static void SetInterval(SqliteCommand command, Guid id, DateTimeOffset start, DateTimeOffset end)
    {
        Set(command, "$id", id.ToString());
        Set(command, "$start", start.ToUnixTimeMilliseconds());
        Set(command, "$end", end.ToUnixTimeMilliseconds());
    }

    private bool IsHealthy()
    {
        using var command = CreateCommand("PRAGMA quick_check(1)");
        return command.ExecuteScalar() is "ok";
    }

    private void DeleteEmpty(SqliteTransaction transaction, string table, IEnumerable<Guid> ids)
    {
        using var command = CreateCommand($"DELETE FROM {table} WHERE id = $id", transaction);
        foreach (var id in ids)
        {
            Set(command, "$id", id.ToString());
            command.ExecuteNonQuery();
        }
    }

    private void Execute(string sql)
    {
        using var command = CreateCommand(sql);
        command.ExecuteNonQuery();
    }

    private SqliteCommand CreateCommand(string sql, SqliteTransaction? transaction = null) =>
        new(sql, _connection, transaction);
}

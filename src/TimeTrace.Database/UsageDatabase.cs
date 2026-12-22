using Microsoft.Data.Sqlite;
using TimeTrace.Core;

namespace TimeTrace.Database;

/// <summary>Stores sessions in a local SQLite file. Not safe for use from several threads at once.</summary>
public sealed class UsageDatabase : ISessionStore, IDisposable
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

            // Write-ahead logging lets reports read while tracking writes, with fewer disk syncs.
            using var command = _connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode = WAL; PRAGMA synchronous = NORMAL;";
            command.ExecuteNonQuery();

            Migrations.Apply(_connection);
        }
        catch
        {
            _connection.Dispose();
            throw;
        }
    }

    public void Save(IReadOnlyCollection<UsageSession> sessions)
    {
        using var transaction = _connection.BeginTransaction();
        foreach (var session in sessions)
        {
            var start = session.Start.ToUnixTimeMilliseconds();
            var end = session.End.ToUnixTimeMilliseconds();
            if (end > start)
            {
                Upsert(transaction, session, start, end);
            }
            else
            {
                Delete(transaction, session.Id);
            }
        }

        transaction.Commit();
    }

    /// <summary>
    /// Active time per application between two moments, longest first. Sessions that cross either
    /// end are cut there, so a session over midnight is shared between both days.
    /// </summary>
    public IReadOnlyList<AppUsage> GetUsage(DateTimeOffset from, DateTimeOffset to)
    {
        using var command = _connection.CreateCommand();
        command.CommandText =
            """
            SELECT a.process_name, a.display_name,
                   SUM(MIN(s.end_utc_ms, $to) - MAX(s.start_utc_ms, $from)) AS duration_ms
            FROM usage_sessions s
            JOIN applications a ON a.id = s.application_id
            WHERE s.end_utc_ms > $from AND s.start_utc_ms < $to
            GROUP BY a.id
            ORDER BY duration_ms DESC, a.display_name
            """;
        command.Parameters.AddWithValue("$from", from.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$to", to.ToUnixTimeMilliseconds());

        var usage = new List<AppUsage>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            usage.Add(new AppUsage(
                reader.GetString(0),
                reader.GetString(1),
                TimeSpan.FromMilliseconds(reader.GetInt64(2))));
        }

        return usage;
    }

    public void Dispose() => _connection.Dispose();

    private void Upsert(SqliteTransaction transaction, UsageSession session, long start, long end)
    {
        using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            INSERT INTO applications (process_name, display_name, executable_path)
            VALUES ($process, $display, $path)
            ON CONFLICT (process_name) DO UPDATE SET
                display_name = excluded.display_name,
                executable_path = COALESCE(excluded.executable_path, executable_path);

            INSERT INTO usage_sessions (id, application_id, start_utc_ms, end_utc_ms)
            SELECT $id, id, $start, $end FROM applications WHERE process_name = $process
            ON CONFLICT (id) DO UPDATE SET end_utc_ms = excluded.end_utc_ms;
            """;
        command.Parameters.AddWithValue("$process", session.App.ProcessName);
        command.Parameters.AddWithValue("$display", session.App.DisplayName);
        command.Parameters.AddWithValue("$path", (object?)session.App.ExecutablePath ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", session.Id.ToString());
        command.Parameters.AddWithValue("$start", start);
        command.Parameters.AddWithValue("$end", end);
        command.ExecuteNonQuery();
    }

    private void Delete(SqliteTransaction transaction, Guid id)
    {
        using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM usage_sessions WHERE id = $id";
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
    }
}

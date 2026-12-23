using HourBasket.Core;
using Microsoft.Data.Sqlite;

namespace HourBasket.Database;

/// <summary>A half-open range of time: Start is included, End is not.</summary>
public readonly record struct TimeRange(DateTimeOffset Start, DateTimeOffset End);

/// <param name="Websites">Time with a known website. It is part of <paramref name="Active"/>, never added to it.</param>
public sealed record UsageTotals(TimeSpan Active, TimeSpan Websites, TimeSpan Idle);

public sealed record AppUsage(AppIdentity App, TimeSpan Duration);

public sealed record WebsiteUsage(string Domain, AppIdentity Browser, TimeSpan Duration);

/// <summary>One app session with the websites visited during it.</summary>
public sealed record TimelineEntry(
    AppIdentity App, DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<TimelineWebsite> Websites)
{
    public TimeSpan Duration => End - Start;
}

public sealed record TimelineWebsite(string Domain, DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;
}

/// <remarks>
/// Sessions that cross either end of a range are cut there. Sessions of one kind never overlap,
/// so only one can cross the start: the last to begin before it. Looking that one up by index means
/// a report reads its own range and not the whole history.
/// </remarks>
public sealed partial class UsageDatabase
{
    private const string UsageInRange =
        """
        s.start_utc_ms < $to AND s.end_utc_ms > $from
        AND s.start_utc_ms >= COALESCE((SELECT MAX(start_utc_ms) FROM usage_sessions WHERE start_utc_ms <= $from), 0)
        """;

    private const string WebsiteInRange =
        """
        w.start_utc_ms < $to AND w.end_utc_ms > $from
        AND w.start_utc_ms >= COALESCE((SELECT MAX(start_utc_ms) FROM website_sessions WHERE start_utc_ms <= $from), 0)
        """;

    private const string IdleInRange =
        """
        i.start_utc_ms < $to AND i.end_utc_ms > $from
        AND i.start_utc_ms >= COALESCE((SELECT MAX(start_utc_ms) FROM idle_sessions WHERE start_utc_ms <= $from), 0)
        """;

    public UsageTotals GetTotals(TimeRange range)
    {
        using var command = CreateRangeCommand(
            $"""
            SELECT
                (SELECT SUM(MIN(s.end_utc_ms, $to) - MAX(s.start_utc_ms, $from)) FROM usage_sessions s WHERE {UsageInRange}),
                (SELECT SUM(MIN(w.end_utc_ms, $to) - MAX(w.start_utc_ms, $from)) FROM website_sessions w WHERE {WebsiteInRange}),
                (SELECT SUM(MIN(i.end_utc_ms, $to) - MAX(i.start_utc_ms, $from)) FROM idle_sessions i WHERE {IdleInRange})
            """,
            range);
        using var reader = command.ExecuteReader();
        reader.Read();
        return new UsageTotals(ReadDuration(reader, 0), ReadDuration(reader, 1), ReadDuration(reader, 2));
    }

    /// <summary>Active time per application, longest first.</summary>
    public IReadOnlyList<AppUsage> GetApps(TimeRange range)
    {
        using var command = CreateRangeCommand(
            $"""
            SELECT a.process_name, a.display_name, a.executable_path,
                   SUM(MIN(s.end_utc_ms, $to) - MAX(s.start_utc_ms, $from)) AS duration
            FROM usage_sessions s
            JOIN applications a ON a.id = s.application_id
            WHERE {UsageInRange}
            GROUP BY a.id
            ORDER BY duration DESC, a.display_name
            """,
            range);
        using var reader = command.ExecuteReader();
        var usage = new List<AppUsage>();
        while (reader.Read())
        {
            usage.Add(new AppUsage(ReadApp(reader, 0), ReadDuration(reader, 3)));
        }

        return usage;
    }

    /// <summary>Time per website and browser, longest first.</summary>
    public IReadOnlyList<WebsiteUsage> GetWebsites(TimeRange range)
    {
        using var command = CreateRangeCommand(
            $"""
            SELECT d.domain, a.process_name, a.display_name, a.executable_path,
                   SUM(MIN(w.end_utc_ms, $to) - MAX(w.start_utc_ms, $from)) AS duration
            FROM website_sessions w
            JOIN websites d ON d.id = w.website_id
            JOIN usage_sessions u ON u.id = w.usage_session_id
            JOIN applications a ON a.id = u.application_id
            WHERE {WebsiteInRange}
            GROUP BY d.id, a.id
            ORDER BY duration DESC, d.domain
            """,
            range);
        using var reader = command.ExecuteReader();
        var usage = new List<WebsiteUsage>();
        while (reader.Read())
        {
            usage.Add(new WebsiteUsage(reader.GetString(0), ReadApp(reader, 1), ReadDuration(reader, 4)));
        }

        return usage;
    }

    /// <summary>Time spent in the app, or on the website and everything under it.</summary>
    public TimeSpan GetUsed(DailyLimit limit, TimeRange range)
    {
        using var command = CreateRangeCommand(
            limit.Domain is null
                ? $"""
                SELECT SUM(MIN(s.end_utc_ms, $to) - MAX(s.start_utc_ms, $from))
                FROM usage_sessions s
                JOIN applications a ON a.id = s.application_id
                WHERE {UsageInRange} AND a.process_name = $name
                """
                : $"""
                SELECT SUM(MIN(w.end_utc_ms, $to) - MAX(w.start_utc_ms, $from))
                FROM website_sessions w
                JOIN websites d ON d.id = w.website_id
                WHERE {WebsiteInRange}
                    AND (d.domain = $name OR substr(d.domain, -length($name) - 1) = '.' || $name)
                """,
            range);
        Set(command, "$name", limit.Domain ?? limit.ProcessName);
        return TimeSpan.FromMilliseconds(command.ExecuteScalar() is long used ? used : 0);
    }

    /// <summary>When each app was last used, by process name.</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> GetAppsLastUsed() => ReadLastUsed(
        """
        SELECT process_name, (SELECT MAX(end_utc_ms) FROM usage_sessions WHERE application_id = a.id) AS last_used
        FROM applications a WHERE last_used IS NOT NULL
        """);

    /// <summary>When each website was last used, by domain.</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> GetWebsitesLastUsed() => ReadLastUsed(
        """
        SELECT domain, (SELECT MAX(end_utc_ms) FROM website_sessions WHERE website_id = d.id) AS last_used
        FROM websites d WHERE last_used IS NOT NULL
        """);

    /// <summary>App sessions in order, each with its websites.</summary>
    public IReadOnlyList<TimelineEntry> GetTimeline(TimeRange range)
    {
        var websites = new Dictionary<string, List<TimelineWebsite>>();
        using (var command = CreateRangeCommand(
            $"""
            SELECT w.usage_session_id, d.domain, MAX(w.start_utc_ms, $from), MIN(w.end_utc_ms, $to)
            FROM website_sessions w
            JOIN websites d ON d.id = w.website_id
            WHERE {WebsiteInRange}
            ORDER BY w.start_utc_ms
            """,
            range))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var session = reader.GetString(0);
                if (!websites.TryGetValue(session, out var list))
                {
                    websites[session] = list = [];
                }

                list.Add(new TimelineWebsite(reader.GetString(1), ReadTime(reader, 2), ReadTime(reader, 3)));
            }
        }

        var entries = new List<TimelineEntry>();
        using (var command = CreateRangeCommand(
            $"""
            SELECT s.id, a.process_name, a.display_name, a.executable_path,
                   MAX(s.start_utc_ms, $from), MIN(s.end_utc_ms, $to)
            FROM usage_sessions s
            JOIN applications a ON a.id = s.application_id
            WHERE {UsageInRange}
            ORDER BY s.start_utc_ms
            """,
            range))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                entries.Add(new TimelineEntry(
                    ReadApp(reader, 1),
                    ReadTime(reader, 4),
                    ReadTime(reader, 5),
                    websites.TryGetValue(reader.GetString(0), out var visited) ? visited : []));
            }
        }

        return entries;
    }

    private static AppIdentity ReadApp(SqliteDataReader reader, int column) => new(
        reader.GetString(column),
        reader.GetString(column + 1),
        reader.IsDBNull(column + 2) ? null : reader.GetString(column + 2));

    private static TimeSpan ReadDuration(SqliteDataReader reader, int column) =>
        reader.IsDBNull(column) ? TimeSpan.Zero : TimeSpan.FromMilliseconds(reader.GetInt64(column));

    private static DateTimeOffset ReadTime(SqliteDataReader reader, int column) =>
        DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(column));

    private Dictionary<string, DateTimeOffset> ReadLastUsed(string sql)
    {
        using var command = CreateCommand(sql);
        using var reader = command.ExecuteReader();
        var lastUsed = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            lastUsed[reader.GetString(0)] = ReadTime(reader, 1);
        }

        return lastUsed;
    }

    private SqliteCommand CreateRangeCommand(string sql, TimeRange range)
    {
        var command = CreateCommand(sql);
        Set(command, "$from", range.Start.ToUnixTimeMilliseconds());
        Set(command, "$to", range.End.ToUnixTimeMilliseconds());
        return command;
    }
}

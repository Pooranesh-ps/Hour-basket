using System.Globalization;
using HourBasket.Core;
using HourBasket.Database;

namespace HourBasket.Presentation;

/// <summary>Builds what each page shows from the database.</summary>
public sealed class UsageService(
    UsageDatabase database, TimeProvider clock, TimeZoneInfo zone, DayOfWeek firstDayOfWeek)
{
    private const int HistoryDays = 30;
    private const int TopCount = 5;

    /// <summary>Sessions below this are mostly passing through a window on the way to another.</summary>
    private static readonly TimeSpan ShortSession = TimeSpan.FromSeconds(30);

    /// <summary>A break up to this long does not start a new line in the timeline.</summary>
    private static readonly TimeSpan ShortBreak = TimeSpan.FromMinutes(5);

    public TimeZoneInfo Zone => zone;

    public DateTimeOffset Now => clock.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(ToLocal(Now));

    public DateTime ToLocal(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, zone).DateTime;

    /// <summary>The daily limits, each with what was used of it today.</summary>
    public IReadOnlyList<LimitRow> GetLimits()
    {
        var limits = database.GetDailyLimits();
        if (limits.Count == 0)
        {
            return [];
        }

        var today = GetPeriod(PeriodKind.Day, Today).ToRange(zone);
        var apps = database.GetKnownApps();
        return [.. limits.Select(limit => new LimitRow(
            limit,
            apps.FirstOrDefault(app => app.ProcessName == limit.ProcessName) ?? new AppIdentity("", "", null),
            database.GetUsed(limit, today)))];
    }

    public Period GetPeriod(PeriodKind kind, DateOnly day) => Period.Containing(kind, day, firstDayOfWeek);

    public DashboardData GetDashboard()
    {
        var range = GetPeriod(PeriodKind.Day, Today).ToRange(zone);
        var totals = database.GetTotals(range);
        var apps = database.GetApps(range);
        var websites = database.GetWebsites(range);
        var timeline = database.GetTimeline(range);

        // Compare with yesterday up to this time of day, or every morning would look like a big drop.
        var yesterday = GetPeriod(PeriodKind.Day, Today.AddDays(-1)).ToRange(zone);
        var sameTime = yesterday.Start + (Now - range.Start);
        var before = database.GetTotals(new TimeRange(
            yesterday.Start, sameTime < yesterday.End ? sameTime : yesterday.End));

        return new DashboardData(
            totals.Active,
            Display.Comparison(totals.Active, before.Active, "yesterday by this time"),
            apps.Count > 0 ? apps[0] : null,
            MergeBrowsers(websites).FirstOrDefault(),
            GetHours(timeline, range),
            ToRows(apps, totals.Active).Take(TopCount).ToList(),
            ToRows(MergeBrowsers(websites), totals.Websites).Take(TopCount).ToList(),
            Enumerable.Reverse(Condense(timeline, ShortSession)).Take(8).ToList());
    }

    public IReadOnlyList<AppRow> GetApps(UsageSort sort)
    {
        var today = Load(PeriodKind.Day);
        var week = Load(PeriodKind.Week);
        var month = Load(PeriodKind.Month);
        var weekTotal = Sum(week.Values.Select(app => app.Duration));
        var lastUsed = database.GetAppsLastUsed();

        var rows = database.GetKnownApps()
            .Where(app => lastUsed.ContainsKey(app.ProcessName))
            .Select(app => new AppRow(
                app,
                Get(today, app),
                Get(week, app),
                Get(month, app),
                Share(Get(week, app), weekTotal),
                LastUsedText(lastUsed[app.ProcessName])));

        return Sort(
            rows, sort, r => r.App.DisplayName, r => r.Today, r => r.Week, r => r.Month, r => lastUsed[r.App.ProcessName]);

        Dictionary<string, AppUsage> Load(PeriodKind kind) =>
            database.GetApps(GetPeriod(kind, Today).ToRange(zone)).ToDictionary(u => u.App.ProcessName);

        static TimeSpan Get(Dictionary<string, AppUsage> usage, AppIdentity app) =>
            usage.TryGetValue(app.ProcessName, out var found) ? found.Duration : TimeSpan.Zero;
    }

    /// <summary>Websites used in the last 30 days or this month.</summary>
    /// <param name="search">Part of a domain, or empty for all.</param>
    /// <param name="browser">A process name, or null for all browsers.</param>
    public IReadOnlyList<WebsiteRow> GetWebsites(UsageSort sort, string search, string? browser)
    {
        var today = Load(GetPeriod(PeriodKind.Day, Today).ToRange(zone));
        var week = Load(GetPeriod(PeriodKind.Week, Today).ToRange(zone));
        var month = Load(GetPeriod(PeriodKind.Month, Today).ToRange(zone));
        var recent = Load(GetRecentRange());
        var lastUsed = database.GetWebsitesLastUsed();

        var rows = recent.Concat(month)
            .DistinctBy(pair => pair.Key)
            .Select(pair => pair.Value)
            .Where(site => site.Domain.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(site => browser is null || site.Browser.ProcessName == browser)
            .Select(site => new WebsiteRow(
                site.Domain,
                site.Browser,
                Get(today, site),
                Get(week, site),
                Get(month, site),
                LastUsedText(lastUsed[site.Domain])));

        return Sort(rows, sort, r => r.Domain, r => r.Today, r => r.Week, r => r.Month, r => lastUsed[r.Domain]);

        Dictionary<(string, string), WebsiteUsage> Load(TimeRange range) =>
            database.GetWebsites(range).ToDictionary(site => (site.Domain, site.Browser.ProcessName));

        static TimeSpan Get(Dictionary<(string, string), WebsiteUsage> usage, WebsiteUsage site) =>
            usage.TryGetValue((site.Domain, site.Browser.ProcessName), out var found) ? found.Duration : TimeSpan.Zero;
    }

    /// <summary>Every session of a day, for export.</summary>
    public IReadOnlyList<TimelineEntry> GetSessions(DateOnly day) =>
        database.GetTimeline(GetPeriod(PeriodKind.Day, day).ToRange(zone));

    /// <summary>A day's sessions, with repeated use of one app joined together.</summary>
    /// <param name="includeShort">Whether to list sessions under 30 seconds.</param>
    public IReadOnlyList<TimelineRow> GetTimeline(DateOnly day, bool includeShort) =>
        Condense(GetSessions(day), includeShort ? TimeSpan.Zero : ShortSession);

    /// <summary>Browsers that have website data, for the filter.</summary>
    public IReadOnlyList<AppIdentity> GetBrowsers() =>
        [.. database.GetWebsites(GetRecentRange()).Select(site => site.Browser).Distinct().OrderBy(b => b.DisplayName)];

    public HistoryData GetAppHistory(string processName) => GetHistory(range => Sum(
        database.GetApps(range).Where(u => u.App.ProcessName == processName).Select(u => u.Duration)));

    public HistoryData GetWebsiteHistory(string domain) => GetHistory(range => Sum(
        database.GetWebsites(range).Where(u => u.Domain == domain).Select(u => u.Duration)));

    public ReportData GetReport(Period period)
    {
        var range = period.ToRange(zone);
        var totals = database.GetTotals(range);
        var apps = database.GetApps(range);
        var websites = database.GetWebsites(range);

        // While a period is still running, compare it with the same part of the one before.
        var previousRange = period.Previous().ToRange(zone);
        var isRunning = Now < range.End;
        var previousEnd = isRunning ? previousRange.Start + (Now - range.Start) : previousRange.End;
        var previous = database.GetTotals(new TimeRange(
            previousRange.Start, previousEnd < previousRange.End ? previousEnd : previousRange.End));

        var bars = period.Kind == PeriodKind.Day
            ? GetHours(database.GetTimeline(range), range)
            : GetDays(period.FirstDay, period.DayCount, r => database.GetTotals(r).Active);
        var daysSoFar = period.Contains(Today) ? Today.DayNumber - period.FirstDay.DayNumber + 1 : period.DayCount;

        var browsers = websites.Select(site => site.Browser.ProcessName).ToHashSet();
        var browserTime = Sum(apps.Where(u => browsers.Contains(u.App.ProcessName)).Select(u => u.Duration));

        return new ReportData(
            period,
            totals,
            Display.Comparison(totals.Active, previous.Active, period.Kind switch
            {
                PeriodKind.Day => "the day before",
                PeriodKind.Week => "the week before",
                _ => "the month before",
            } + (isRunning ? " by this point" : "")),
            totals.Active / Math.Max(1, daysSoFar),
            browserTime - totals.Websites,
            bars,
            ToRows(apps, totals.Active).ToList(),
            ToRows(MergeBrowsers(websites), totals.Websites).ToList());
    }

    private static IEnumerable<UsageRow> ToRows(IEnumerable<AppUsage> apps, TimeSpan total) =>
        apps.Select(u => new UsageRow(u.App.DisplayName, u.App, null, u.Duration, Share(u.Duration, total)));

    private static IEnumerable<UsageRow> ToRows(IEnumerable<WebsiteUsage> websites, TimeSpan total) =>
        websites.Select(u => new UsageRow(u.Domain, u.Browser, u.Domain, u.Duration, Share(u.Duration, total)));

    /// <summary>Adds up a website's time across browsers. The browser used most is kept.</summary>
    private static IEnumerable<WebsiteUsage> MergeBrowsers(IEnumerable<WebsiteUsage> websites) =>
        websites
            .GroupBy(site => site.Domain)
            .Select(group => group.First() with { Duration = Sum(group.Select(site => site.Duration)) })
            .OrderByDescending(site => site.Duration);

    private static List<T> Sort<T>(
        IEnumerable<T> rows,
        UsageSort sort,
        Func<T, string> name,
        Func<T, TimeSpan> today,
        Func<T, TimeSpan> week,
        Func<T, TimeSpan> month,
        Func<T, DateTimeOffset> lastUsed)
    {
        var sorted = sort switch
        {
            UsageSort.MostUsed => rows.OrderByDescending(today).ThenByDescending(week).ThenByDescending(month),
            UsageSort.LeastUsed => rows.OrderBy(today).ThenBy(week).ThenBy(month),
            UsageSort.Recent => rows.OrderByDescending(lastUsed),
            _ => rows.OrderBy(name, StringComparer.CurrentCultureIgnoreCase),
        };
        return [.. sorted.ThenBy(name, StringComparer.CurrentCultureIgnoreCase)];
    }

    private static TimeSpan Sum(IEnumerable<TimeSpan> times) =>
        times.Aggregate(TimeSpan.Zero, (total, time) => total + time);

    private static double Share(TimeSpan part, TimeSpan total) => total > TimeSpan.Zero ? part / total : 0;

    private string LastUsedText(DateTimeOffset time) => Display.LastUsed(time, Now, zone);

    private List<TimelineRow> Condense(IReadOnlyList<TimelineEntry> sessions, TimeSpan minimum)
    {
        var rows = new List<TimelineRow>();
        var group = new List<TimelineEntry>();
        foreach (var session in sessions.Where(s => s.Duration >= minimum))
        {
            if (group.Count > 0
                && (!group[0].App.IsSameApp(session.App) || session.Start - group[^1].End > ShortBreak))
            {
                rows.Add(ToRow(group));
                group.Clear();
            }

            group.Add(session);
        }

        if (group.Count > 0)
        {
            rows.Add(ToRow(group));
        }

        return rows;

        TimelineRow ToRow(List<TimelineEntry> joined) => new(
            joined[0].App,
            ToLocal(joined[0].Start),
            ToLocal(joined[^1].End),
            Sum(joined.Select(s => s.Duration)),
            [.. joined
                .SelectMany(s => s.Websites)
                .GroupBy(site => site.Domain)
                .Select(visits => new TimelineSite(
                    visits.Key, ToLocal(visits.First().Start), Sum(visits.Select(v => v.Duration))))
                .Where(site => site.Duration >= minimum)]);
    }

    private TimeRange GetRecentRange() => new(
        LocalDay.ToUtcRange(Today.AddDays(1 - HistoryDays), zone).Start,
        LocalDay.ToUtcRange(Today, zone).End);

    private HistoryData GetHistory(Func<TimeRange, TimeSpan> measure)
    {
        var days = GetDays(Today.AddDays(1 - HistoryDays), HistoryDays, measure);
        var total = Sum(days.Select(day => day.Value));
        return new HistoryData(total, total / HistoryDays, days.Count(day => day.Value > TimeSpan.Zero), days);
    }

    private List<ChartBar> GetDays(DateOnly first, int count, Func<TimeRange, TimeSpan> measure)
    {
        var culture = CultureInfo.CurrentCulture;
        var bars = new List<ChartBar>();
        for (var i = 0; i < count; i++)
        {
            var day = first.AddDays(i);
            var label = count <= 7 ? day.ToString("ddd", culture) : i % 5 == 0 ? day.ToString("d MMM", culture) : "";
            var (start, end) = LocalDay.ToUtcRange(day, zone);
            bars.Add(new ChartBar(
                label,
                day.ToString("dddd d MMMM", culture),
                start > Now ? TimeSpan.Zero : measure(new TimeRange(start, end))));
        }

        return bars;
    }

    /// <summary>Active time per hour on the clock. An hour that happens twice is added together.</summary>
    private List<ChartBar> GetHours(IReadOnlyList<TimelineEntry> timeline, TimeRange range)
    {
        var hours = new TimeSpan[24];
        for (var start = range.Start; start < range.End;)
        {
            // Some time zones are offset by 30 or 45 minutes, so step to the next local hour.
            var local = ToLocal(start);
            var end = start + TimeSpan.FromMinutes(60 - local.Minute);
            foreach (var entry in timeline)
            {
                var from = entry.Start > start ? entry.Start : start;
                var to = entry.End < end ? entry.End : end;
                if (to > from)
                {
                    hours[local.Hour] += to - from;
                }
            }

            start = end;
        }

        return [.. hours.Select((time, hour) =>
        {
            var name = new TimeOnly(hour, 0).ToString("t", CultureInfo.CurrentCulture);
            return new ChartBar(hour % 6 == 0 ? name : "", name, time);
        })];
    }
}

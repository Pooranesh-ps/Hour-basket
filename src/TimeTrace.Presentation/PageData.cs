using TimeTrace.Core;
using TimeTrace.Database;

namespace TimeTrace.Presentation;

/// <summary>One bar of a chart.</summary>
/// <param name="Label">Short text under the bar. It can be empty when there is no room for every label.</param>
/// <param name="Title">Full name, for the tooltip and screen readers.</param>
public sealed record ChartBar(string Label, string Title, TimeSpan Value);

public sealed record DashboardData(
    TimeSpan Today,
    string Comparison,
    AppUsage? TopApp,
    WebsiteUsage? TopWebsite,
    IReadOnlyList<ChartBar> Hours,
    IReadOnlyList<UsageRow> Apps,
    IReadOnlyList<UsageRow> Websites,
    IReadOnlyList<TimelineEntry> Recent);

/// <summary>A name with its time and its share of a total.</summary>
/// <param name="Share">From 0 to 1.</param>
public sealed record UsageRow(string Name, AppIdentity App, string? Domain, TimeSpan Duration, double Share)
{
    public string DurationText => Display.Duration(Duration);

    public string ShareText => Display.Percent(Share);

    /// <summary>For progress bars, which count to 100.</summary>
    public double Percentage => Share * 100;
}

public sealed record AppRow(
    AppIdentity App, TimeSpan Today, TimeSpan Week, TimeSpan Month, double ShareOfWeek, DateTimeOffset? LastUsed);

public sealed record WebsiteRow(
    string Domain, AppIdentity Browser, TimeSpan Today, TimeSpan Week, TimeSpan Month, DateTimeOffset? LastUsed);

public enum UsageSort
{
    MostUsed,
    LeastUsed,
    Name,
    Recent,
}

/// <param name="UnknownWebsite">
/// Browser time without a website: the extension was missing, the site is excluded, or it was a
/// page such as settings. Only browsers with some website data are included.
/// </param>
public sealed record ReportData(
    Period Period,
    UsageTotals Totals,
    string Comparison,
    TimeSpan DailyAverage,
    TimeSpan UnknownWebsite,
    IReadOnlyList<ChartBar> Bars,
    IReadOnlyList<UsageRow> Apps,
    IReadOnlyList<UsageRow> Websites);

/// <summary>The last 30 days of one app or website.</summary>
public sealed record HistoryData(
    TimeSpan Total, TimeSpan DailyAverage, int DaysUsed, IReadOnlyList<ChartBar> Days);

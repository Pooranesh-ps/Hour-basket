using System.Globalization;
using HourBasket.Core;
using HourBasket.Database;

namespace HourBasket.Presentation;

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
    IReadOnlyList<TimelineRow> Recent);

/// <summary>Back-to-back use of one app, shown as one line.</summary>
/// <param name="Active">Time used, which leaves out short breaks between <paramref name="Start"/> and the end.</param>
/// <param name="Websites">Websites in order of their first visit. Their time is part of Active.</param>
public sealed record TimelineRow(
    AppIdentity App, DateTime Start, DateTime End, TimeSpan Active, IReadOnlyList<TimelineSite> Websites)
{
    public string StartText => Start.ToString("t", CultureInfo.CurrentCulture);

    public string DurationText => Display.Duration(Active);

    public bool Equals(TimelineRow? other) => other is not null
        && (App, Start, End, Active) == (other.App, other.Start, other.End, other.Active)
        && Websites.SequenceEqual(other.Websites);

    public override int GetHashCode() => HashCode.Combine(App, Start, End, Active);
}

public sealed record TimelineSite(string Domain, DateTime Start, TimeSpan Duration)
{
    public string StartText => Start.ToString("t", CultureInfo.CurrentCulture);

    public string DurationText => Display.Duration(Duration);
}

/// <summary>One line of a timeline: a use of an app, or a website that was open during it.</summary>
/// <param name="IsLast">Whether the next line is about another use.</param>
public sealed record TimelineLine(TimelineRow Row, TimelineSite? Site, bool IsLast)
{
    public static List<TimelineLine> From(IReadOnlyList<TimelineRow> rows) =>
    [
        .. rows.SelectMany(row => row.Websites
            .Select((site, i) => new TimelineLine(row, site, i == row.Websites.Count - 1))
            .Prepend(new TimelineLine(row, null, row.Websites.Count == 0))),
    ];
}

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
    AppIdentity App, TimeSpan Today, TimeSpan Week, TimeSpan Month, double ShareOfWeek, string LastUsedText)
{
    public string TodayText => Display.Duration(Today);

    public string WeekText => Display.Duration(Week);

    public string MonthText => Display.Duration(Month);

    public string ShareText => Display.Percent(ShareOfWeek);

    /// <summary>What a screen reader says for the row.</summary>
    public override string ToString() =>
        $"{App.DisplayName}, {TodayText} today, {WeekText} this week, {MonthText} this month, {ShareText} of the week. {LastUsedText}";
}

public sealed record WebsiteRow(
    string Domain, AppIdentity Browser, TimeSpan Today, TimeSpan Week, TimeSpan Month, string LastUsedText)
{
    public string TodayText => Display.Duration(Today);

    public string WeekText => Display.Duration(Week);

    public string MonthText => Display.Duration(Month);

    /// <summary>What a screen reader says for the row.</summary>
    public override string ToString() =>
        $"{Domain} in {Browser.DisplayName}, {TodayText} today, {WeekText} this week, {MonthText} this month. {LastUsedText}";
}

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

/// <summary>A daily limit with what was used of it today.</summary>
public sealed record LimitRow(DailyLimit Limit, AppIdentity App, TimeSpan UsedToday)
{
    public string Name => Limit.Name;

    public string UsedText => $"{Display.Duration(UsedToday)} of {Display.Duration(Limit.Time)} today";

    public string RemoveLabel => $"Remove the limit for {Name}";

    public override string ToString() => $"{Name}, {UsedText}";
}

/// <summary>An app or website that is never tracked. It is a website when there is a domain.</summary>
public sealed record Exclusion(string Name, AppIdentity App, string? Domain)
{
    public string RemoveLabel => $"Track {Name} again";
}

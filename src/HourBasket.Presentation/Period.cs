using System.Globalization;
using HourBasket.Core;
using HourBasket.Database;

namespace HourBasket.Presentation;

public enum PeriodKind
{
    Day,
    Week,
    Month,
}

/// <summary>A local day, week or month.</summary>
public sealed record Period(PeriodKind Kind, DateOnly FirstDay, DateOnly LastDay)
{
    public int DayCount => LastDay.DayNumber - FirstDay.DayNumber + 1;

    public static Period Containing(PeriodKind kind, DateOnly day, DayOfWeek firstDayOfWeek)
    {
        switch (kind)
        {
            case PeriodKind.Week:
                var start = day.AddDays(-(((int)day.DayOfWeek - (int)firstDayOfWeek + 7) % 7));
                return new Period(kind, start, start.AddDays(6));
            case PeriodKind.Month:
                var first = new DateOnly(day.Year, day.Month, 1);
                return new Period(kind, first, first.AddMonths(1).AddDays(-1));
            default:
                return new Period(kind, day, day);
        }
    }

    public Period Previous() => Move(-1);

    public Period Next() => Move(1);

    public bool Contains(DateOnly day) => day >= FirstDay && day <= LastDay;

    public TimeRange ToRange(TimeZoneInfo zone) =>
        new(LocalDay.ToUtcRange(FirstDay, zone).Start, LocalDay.ToUtcRange(LastDay, zone).End);

    public string Title(DateOnly today)
    {
        var culture = CultureInfo.CurrentCulture;
        return Kind switch
        {
            PeriodKind.Day when FirstDay == today => "Today",
            PeriodKind.Day when FirstDay == today.AddDays(-1) => "Yesterday",
            PeriodKind.Day => FirstDay.ToString("ddd d MMM yyyy", culture),
            PeriodKind.Week => $"{FirstDay.ToString("d MMM", culture)} – {LastDay.ToString("d MMM yyyy", culture)}",
            _ => FirstDay.ToString("MMMM yyyy", culture),
        };
    }

    private Period Move(int direction) => Kind switch
    {
        PeriodKind.Month => Containing(Kind, FirstDay.AddMonths(direction), default),
        PeriodKind.Week => new Period(Kind, FirstDay.AddDays(7 * direction), LastDay.AddDays(7 * direction)),
        _ => new Period(Kind, FirstDay.AddDays(direction), LastDay.AddDays(direction)),
    };
}

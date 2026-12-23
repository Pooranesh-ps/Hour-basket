namespace HourBasket.Core;

/// <summary>Converts a local calendar day to the UTC range it covers.</summary>
public static class LocalDay
{
    /// <summary>The range is 23 or 25 hours long on days when the clocks change.</summary>
    public static (DateTimeOffset Start, DateTimeOffset End) ToUtcRange(DateOnly day, TimeZoneInfo zone) =>
        (StartOf(day, zone), StartOf(day.AddDays(1), zone));

    private static DateTimeOffset StartOf(DateOnly day, TimeZoneInfo zone)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);

        // In some time zones the clocks go forward at midnight, so the day starts later.
        while (zone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddMinutes(1);
        }

        // Where midnight happens twice, the day starts at the first one.
        var offset = zone.IsAmbiguousTime(midnight)
            ? zone.GetAmbiguousTimeOffsets(midnight).Max()
            : zone.GetUtcOffset(midnight);

        return new DateTimeOffset(midnight, offset).ToUniversalTime();
    }
}

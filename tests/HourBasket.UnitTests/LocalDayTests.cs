using HourBasket.Core;

namespace HourBasket.UnitTests;

public class LocalDayTests
{
    [Theory]
    [InlineData("Asia/Kolkata", "2026-12-22", "2026-12-21T18:30Z", 24)]
    [InlineData("America/New_York", "2026-03-08", "2026-03-08T05:00Z", 23)] // Clocks go forward.
    [InlineData("America/New_York", "2026-11-01", "2026-11-01T04:00Z", 25)] // Clocks go back.
    [InlineData("America/Santiago", "2025-09-07", "2025-09-07T04:00Z", 23)] // Midnight is skipped.
    [InlineData("America/Havana", "2025-11-02", "2025-11-02T04:00Z", 25)] // Midnight happens twice.
    public void Covers_the_whole_local_day(string zone, string day, string expectedStart, int expectedHours)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;

        var (start, end) = LocalDay.ToUtcRange(
            DateOnly.Parse(day, culture), TimeZoneInfo.FindSystemTimeZoneById(zone));

        Assert.Equal(DateTimeOffset.Parse(expectedStart, culture), start);
        Assert.Equal(TimeSpan.FromHours(expectedHours), end - start);
    }
}

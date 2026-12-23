using System.Globalization;

namespace HourBasket.Presentation;

/// <summary>Picks a round top value for a chart of durations.</summary>
public static class ChartScale
{
    private static readonly int[] MinuteSteps = [10, 20, 30, 60, 120, 240, 360, 480, 600, 720, 960, 1200, 1440];

    public static TimeSpan GetMaximum(TimeSpan longest)
    {
        foreach (var minutes in MinuteSteps)
        {
            if (longest.TotalMinutes <= minutes)
            {
                return TimeSpan.FromMinutes(minutes);
            }
        }

        return TimeSpan.FromHours(Math.Ceiling(longest.TotalHours));
    }

    public static string GetLabel(TimeSpan value) => value.TotalMinutes < 60
        ? string.Create(CultureInfo.CurrentCulture, $"{value.TotalMinutes:0}m")
        : string.Create(CultureInfo.CurrentCulture, $"{value.TotalHours:0.#}h");
}

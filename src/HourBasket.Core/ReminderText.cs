using System.Globalization;

namespace HourBasket.Core;

/// <summary>Words a reminder as information, not as a warning or a failure.</summary>
public static class ReminderText
{
    public static (string Title, string Text) Describe(LimitReminder reminder)
    {
        var (limit, remaining) = reminder;
        var planned = Describe(limit.Time);
        if (remaining > TimeSpan.Zero)
        {
            var minutes = Math.Max(1, (int)Math.Round(remaining.TotalMinutes));
            return ($"{limit.Name}: {Describe(TimeSpan.FromMinutes(minutes))} left", $"You planned {planned} for today.");
        }

        return ($"{limit.Name}: {planned} today", "That is the time you planned. Select this for 10 more minutes.");
    }

    private static string Describe(TimeSpan time)
    {
        var (hours, minutes) = ((int)time.TotalHours, time.Minutes);
        return hours == 0 ? Count(minutes, "minute")
            : minutes == 0 ? Count(hours, "hour")
            : $"{Count(hours, "hour")} {Count(minutes, "minute")}";
    }

    private static string Count(int number, string unit) =>
        string.Create(CultureInfo.InvariantCulture, $"{number} {unit}{(number == 1 ? "" : "s")}");
}

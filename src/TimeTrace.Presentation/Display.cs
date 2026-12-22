using System.Globalization;

namespace TimeTrace.Presentation;

/// <summary>Turns values into the text shown in the dashboard.</summary>
public static class Display
{
    /// <summary>For example "2h 05m", "14m" or "40s".</summary>
    public static string Duration(TimeSpan time)
    {
        if (time < TimeSpan.FromMinutes(1))
        {
            return string.Create(CultureInfo.CurrentCulture, $"{(int)time.TotalSeconds}s");
        }

        return time < TimeSpan.FromHours(1)
            ? string.Create(CultureInfo.CurrentCulture, $"{time.Minutes}m")
            : string.Create(CultureInfo.CurrentCulture, $"{(int)time.TotalHours}h {time.Minutes:00}m");
    }

    public static string Percent(double share) =>
        share is > 0 and < 0.01 ? "<1%" : share.ToString("P0", CultureInfo.CurrentCulture);

    /// <summary>For example "35m more than yesterday".</summary>
    public static string Comparison(TimeSpan current, TimeSpan previous, string previousName)
    {
        if (previous == TimeSpan.Zero)
        {
            return $"Nothing recorded {previousName}";
        }

        var difference = current - previous;
        if (difference.Duration() < TimeSpan.FromMinutes(1))
        {
            return $"About the same as {previousName}";
        }

        return $"{Duration(difference.Duration())} {(difference > TimeSpan.Zero ? "more" : "less")} than {previousName}";
    }

    public static string LastUsed(DateTimeOffset? time, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (time is not { } used)
        {
            return "";
        }

        var ago = now - used;
        if (ago < TimeSpan.FromMinutes(2))
        {
            return "Just now";
        }

        if (ago < TimeSpan.FromHours(1))
        {
            return $"{(int)ago.TotalMinutes} min ago";
        }

        var local = TimeZoneInfo.ConvertTime(used, zone).DateTime;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var days = today.DayNumber - DateOnly.FromDateTime(local).DayNumber;
        return days switch
        {
            0 => local.ToString("t", CultureInfo.CurrentCulture),
            1 => $"Yesterday, {local.ToString("t", CultureInfo.CurrentCulture)}",
            _ => local.ToString("d MMM yyyy", CultureInfo.CurrentCulture),
        };
    }
}

namespace HourBasket.Presentation;

/// <summary>Says in words what a chart shows.</summary>
public static class ChartText
{
    /// <summary>The line above a chart, so that nobody has to compare bars.</summary>
    /// <param name="average">What the chart marks with a dashed line, if anything.</param>
    public static string Describe(IReadOnlyList<ChartBar> bars, TimeSpan? average)
    {
        if (FindLongest(bars) is not { } longest)
        {
            return "";
        }

        var text = $"Most time: {longest.Title}, {Display.Duration(longest.Value)}.";
        return average is { } line ? $"{text} The dashed line is the daily average, {Display.Duration(line)}." : text;
    }

    /// <summary>One sentence for screen readers. Names longer than 512 characters are too long to listen to.</summary>
    public static string Summarize(IReadOnlyList<ChartBar> bars) =>
        FindLongest(bars) is { } longest
            ? $"Bar chart. Most time: {longest.Title}, {Display.Duration(longest.Value)}."
            : "Bar chart. Nothing recorded.";

    /// <summary>Every bar with any time.</summary>
    public static string List(IReadOnlyList<ChartBar> bars) => string.Join(
        ", ", bars.Where(bar => bar.Value > TimeSpan.Zero).Select(bar => $"{bar.Title} {Display.Duration(bar.Value)}"));

    private static ChartBar? FindLongest(IReadOnlyList<ChartBar> bars) =>
        bars.Where(bar => bar.Value > TimeSpan.Zero).MaxBy(bar => bar.Value);
}

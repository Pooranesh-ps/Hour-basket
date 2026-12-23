namespace HourBasket.Presentation;

/// <summary>Says in words what a chart shows, for screen readers.</summary>
public static class ChartText
{
    /// <summary>One sentence. Names longer than 512 characters are too long to listen to.</summary>
    public static string Summarize(IReadOnlyList<ChartBar> bars) =>
        bars.Where(bar => bar.Value > TimeSpan.Zero).MaxBy(bar => bar.Value) is { } longest
            ? $"Bar chart. Most time: {longest.Title}, {Display.Duration(longest.Value)}."
            : "Bar chart. Nothing recorded.";

    /// <summary>Every bar with any time.</summary>
    public static string List(IReadOnlyList<ChartBar> bars) => string.Join(
        ", ", bars.Where(bar => bar.Value > TimeSpan.Zero).Select(bar => $"{bar.Title} {Display.Duration(bar.Value)}"));
}

using HourBasket.Core;
using HourBasket.Presentation;

namespace HourBasket.UnitTests;

public sealed class ScreenReaderTextTests
{
    private static readonly AppIdentity Edge = new("msedge", "Microsoft Edge", null);

    [Fact]
    public void A_chart_is_summarized_by_its_longest_bar()
    {
        ChartBar[] bars =
        [
            new("Mon", "Monday", TimeSpan.FromMinutes(20)),
            new("Tue", "Tuesday", TimeSpan.Zero),
            new("Wed", "Wednesday", TimeSpan.FromMinutes(95)),
        ];

        Assert.Equal("Bar chart. Most time: Wednesday, 1h 35m.", ChartText.Summarize(bars));
        Assert.Equal("Monday 20m, Wednesday 1h 35m", ChartText.List(bars));
        Assert.Equal("Bar chart. Nothing recorded.", ChartText.Summarize([bars[1]]));
        Assert.Equal("Most time: Wednesday, 1h 35m.", ChartText.Describe(bars, null));
        Assert.Equal(
            "Most time: Wednesday, 1h 35m. The dashed line is the daily average, 38m.",
            ChartText.Describe(bars, TimeSpan.FromMinutes(38)));
        Assert.Equal("", ChartText.Describe([bars[1]], null));
    }

    [Fact]
    public void Rows_are_read_as_words()
    {
        var hour = TimeSpan.FromHours(1);
        var app = new AppRow(Edge, TimeSpan.FromMinutes(5), hour, 2 * hour, 0.25, "Just now");
        var website = new WebsiteRow("example.com", Edge, TimeSpan.FromMinutes(5), hour, 2 * hour, "Just now");

        Assert.Equal($"Microsoft Edge, 5m today, 1h 00m this week, 2h 00m this month, {app.ShareText} of the week. Just now", app.ToString());
        Assert.Equal("example.com in Microsoft Edge, 5m today, 1h 00m this week, 2h 00m this month. Just now", website.ToString());
    }
}

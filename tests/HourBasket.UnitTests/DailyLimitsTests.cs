using HourBasket.Core;

namespace HourBasket.UnitTests;

public sealed class DailyLimitsTests
{
    private static readonly DateOnly Today = new(2026, 12, 23);
    private static readonly AppIdentity Chrome = new("chrome", "Google Chrome", null);
    private static readonly DailyLimit Site = new("youtube.com", null, "youtube.com", TimeSpan.FromHours(1));
    private static readonly DailyLimit App = new("Google Chrome", "chrome", null, TimeSpan.FromHours(2));

    private readonly Dictionary<DailyLimit, TimeSpan> _used = [];
    private readonly DailyLimits _limits;
    private int _reads;

    public DailyLimitsTests() => _limits = new DailyLimits((limit, _) =>
    {
        _reads++;
        return _used.GetValueOrDefault(limit);
    });

    [Fact]
    public void Reminds_once_before_and_once_at_the_limit()
    {
        Assert.Null(Check(Site, minutes: 56));
        Assert.Equal(new LimitReminder(Site, TimeSpan.FromMinutes(3)), Check(Site, minutes: 57));
        Assert.Null(Check(Site, minutes: 58));
        Assert.Equal(new LimitReminder(Site, TimeSpan.Zero), Check(Site, minutes: 60));
        Assert.Null(Check(Site, minutes: 61));
        Assert.Null(Check(Site, minutes: 600));
    }

    [Fact]
    public void More_time_is_counted_from_when_it_was_asked_for()
    {
        Check(Site, minutes: 62);
        _limits.Extend(Site, TimeSpan.FromMinutes(10));

        Assert.Null(Check(Site, minutes: 71));
        Assert.Equal(new LimitReminder(Site, TimeSpan.Zero), Check(Site, minutes: 72));
        Assert.Null(Check(Site, minutes: 73));
    }

    [Fact]
    public void The_next_day_starts_afresh()
    {
        Check(Site, minutes: 60);

        Assert.NotNull(Check(Site, minutes: 60, day: Today.AddDays(1)));
    }

    [Fact]
    public void Only_what_is_in_front_is_looked_up()
    {
        _used[Site] = _used[App] = TimeSpan.FromHours(5);

        Assert.Null(_limits.Check([Site, App], new AppIdentity("Code", "Code", null), null, Today));
        Assert.Null(_limits.Check([Site], Chrome, "notyoutube.com", Today));
        Assert.Null(_limits.Check([Site, App], null, null, Today));
        Assert.Equal(0, _reads);

        // One reminder at a time. The second comes with the next check.
        Assert.Equal(Site, _limits.Check([Site, App], Chrome, "m.youtube.com", Today)?.Limit);
        Assert.Equal(App, _limits.Check([Site, App], Chrome, "m.youtube.com", Today)?.Limit);
    }

    [Theory]
    [InlineData(60, 0, "youtube.com: 1 hour today", "That is the time you planned. Select this for 10 more minutes.")]
    [InlineData(90, 170, "youtube.com: 3 minutes left", "You planned 1 hour 30 minutes for today.")]
    [InlineData(45, 20, "youtube.com: 1 minute left", "You planned 45 minutes for today.")]
    public void Reminders_inform_without_judging(int limitMinutes, int secondsLeft, string title, string text)
    {
        var reminder = new LimitReminder(
            Site with { Time = TimeSpan.FromMinutes(limitMinutes) }, TimeSpan.FromSeconds(secondsLeft));

        Assert.Equal((title, text), ReminderText.Describe(reminder));
    }

    private LimitReminder? Check(DailyLimit limit, int minutes, DateOnly? day = null)
    {
        _used[limit] = TimeSpan.FromMinutes(minutes);
        return _limits.Check([limit], Chrome, "youtube.com", day ?? Today);
    }
}

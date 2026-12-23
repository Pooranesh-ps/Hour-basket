using HourBasket.Core;

namespace HourBasket.UnitTests;

public class SessionTrackerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly AppIdentity Brave = new("brave", "Brave Browser", @"C:\Apps\brave.exe");
    private static readonly AppIdentity Code = new("Code", "Visual Studio Code", @"C:\Apps\Code.exe");

    private readonly SessionTracker _tracker = new();
    private TrackingOptions _options = new();

    [Fact]
    public void Staying_in_one_app_makes_one_session()
    {
        Use(Brave, fromSecond: 0, toSecond: 90);

        AssertSessions((Brave, 0, 90));
    }

    [Fact]
    public void Switching_apps_makes_back_to_back_sessions()
    {
        Use(Brave, 0, 9);
        Use(Code, 10, 30);
        Use(Brave, 31, 40);

        AssertSessions((Brave, 0, 10), (Code, 10, 31), (Brave, 31, 40));
    }

    [Fact]
    public void An_updated_app_path_does_not_split_the_session()
    {
        Use(Brave, 0, 5);
        Use(Brave with { ProcessName = "BRAVE", ExecutablePath = @"C:\New\brave.exe" }, 6, 10);

        AssertSessions((Brave, 0, 10));
    }

    [Fact]
    public void No_foreground_app_ends_the_session()
    {
        Use(Brave, 0, 9);
        Use(null, 10, 20);
        Use(Brave, 21, 30);

        AssertSessions((Brave, 0, 10), (Brave, 21, 30));
    }

    [Fact]
    public void Going_idle_ends_the_session_at_the_last_input()
    {
        Use(Brave, 0, 30);
        Idle(Brave, lastInputSecond: 30, fromSecond: 31, toSecond: 200);

        AssertSessions((Brave, 0, 30));
    }

    [Fact]
    public void A_pause_shorter_than_the_threshold_still_counts()
    {
        Use(Brave, 0, 30);
        Idle(Brave, 30, 31, 89);
        Use(Brave, 90, 100);

        AssertSessions((Brave, 0, 100));
    }

    [Fact]
    public void Input_after_idling_starts_a_new_session()
    {
        Use(Brave, 0, 30);
        Idle(Brave, 30, 31, 200);
        Use(Brave, 201, 220);

        AssertSessions((Brave, 0, 30), (Brave, 201, 220));
    }

    [Fact]
    public void An_app_that_appeared_after_the_last_input_gets_no_time()
    {
        Use(Brave, 0, 30);
        Idle(Code, lastInputSecond: 30, fromSecond: 40, toSecond: 100);

        var sessions = Finish().Usage;
        Assert.Equal([Brave, Code], sessions.Select(s => s.App));
        Assert.Equal(TimeSpan.Zero, sessions.Last().Duration);
    }

    [Fact]
    public void Sleep_is_not_counted()
    {
        Use(Brave, 0, 30);
        Use(Brave, 3600, 3610);

        AssertSessions((Brave, 0, 30), (Brave, 3600, 3610));
    }

    [Fact]
    public void Idling_before_sleep_is_not_counted_either()
    {
        Use(Brave, 0, 30);
        Idle(Brave, 30, 31, 70);
        Observe(Brave, 3600, idleSeconds: 3570);

        AssertSessions((Brave, 0, 70));
    }

    [Fact]
    public void A_small_clock_correction_never_overlaps_counted_time()
    {
        Use(Brave, 0, 30);
        Use(Code, 25, 40);

        AssertSessions((Brave, 0, 30), (Code, 30, 40));
    }

    [Fact]
    public void Tracking_continues_after_the_clock_is_set_back()
    {
        Use(Brave, 0, 30);
        Use(Brave, -7200, -7190);

        AssertSessions((Brave, 0, 30), (Brave, -7200, -7190));
    }

    [Fact]
    public void Idle_time_runs_from_the_last_input_to_the_next()
    {
        Use(Brave, 0, 30);
        Idle(Brave, 30, 31, 200);
        Use(Brave, 201, 220);

        var idle = Assert.Single(Finish().Idle);
        Assert.Equal((At(30), At(201)), (idle.Start, idle.End));
    }

    [Fact]
    public void Idle_time_does_not_include_sleep()
    {
        Use(Brave, 0, 30);
        Idle(Brave, 30, 31, 200);
        Idle(Brave, 30, 3600, 3700);

        Assert.Equal(
            [(At(30), At(200)), (At(3600), At(3700))],
            Finish().Idle.Select(s => (s.Start, s.End)));
    }

    [Fact]
    public void The_idle_threshold_is_reached_exactly_on_time()
    {
        Use(Brave, 0, 0);
        Idle(Brave, 0, 1, 59);
        Assert.False(_tracker.IsIdle);

        Idle(Brave, 0, 60, 60);
        Assert.True(_tracker.IsIdle);
    }

    [Fact]
    public void Watching_a_video_counts_without_input()
    {
        Use(Brave, 0, 10);
        Idle(Brave, 10, 11, 600, isVideoPlaying: true);
        Idle(Brave, 10, 601, 900);

        AssertSessions((Brave, 0, 600));
    }

    [Fact]
    public void Watching_a_video_does_not_count_when_turned_off()
    {
        _options = _options with { CountVideoAsActive = false };
        Use(Brave, 0, 10);
        Idle(Brave, 10, 11, 600, isVideoPlaying: true);

        AssertSessions((Brave, 0, 10));
    }

    [Fact]
    public void A_display_kept_on_all_night_stops_counting()
    {
        _options = _options with { MaxVideoWithoutInput = TimeSpan.FromMinutes(10) };
        Use(Brave, 0, 0);
        Idle(Brave, 0, 1, 3600, isVideoPlaying: true);

        AssertSessions((Brave, 0, 599));
    }

    [Fact]
    public void Website_time_is_a_breakdown_of_browser_time()
    {
        Use(Brave, 0, 3599, "youtube.com");
        Use(Brave, 3600, 5999, "github.com");
        Use(Brave, 6000, 7200, "reddit.com");

        var batch = Finish();
        var browser = Assert.Single(batch.Usage);
        Assert.Equal(TimeSpan.FromMinutes(120), browser.Duration);
        Assert.Equal(
            [("youtube.com", 60.0), ("github.com", 40), ("reddit.com", 20)],
            batch.Websites.Select(s => (s.Domain, s.Duration.TotalMinutes)));
        Assert.All(batch.Websites, s => Assert.Equal(browser.Id, s.UsageSessionId));
    }

    [Fact]
    public void A_page_without_a_website_is_browser_time_only()
    {
        Use(Brave, 0, 9, "github.com");
        Use(Brave, 10, 19);
        Use(Brave, 20, 30, "github.com");

        var batch = Finish();
        Assert.Equal(TimeSpan.FromSeconds(30), Assert.Single(batch.Usage).Duration);
        Assert.Equal([10.0, 10.0], batch.Websites.Select(s => s.Duration.TotalSeconds));
    }

    [Fact]
    public void Website_time_stops_when_the_browser_leaves_the_front()
    {
        Use(Brave, 0, 9, "github.com");
        Use(Code, 10, 100);

        var website = Assert.Single(Finish().Websites);
        Assert.Equal((At(0), At(10)), (website.Start, website.End));
    }

    [Fact]
    public void Website_time_is_cut_back_to_the_last_input_too()
    {
        Use(Brave, 0, 30, "github.com");
        Idle(Brave, 30, 31, 200, domain: "github.com");

        Assert.Equal(At(30), Assert.Single(Finish().Websites).End);
    }

    [Fact]
    public void Random_activity_never_overlaps_or_exceeds_real_time()
    {
        var random = new Random(20261222);
        AppIdentity?[] apps = [Brave, Code, null];
        string?[] domains = ["github.com", "youtube.com", null];
        var second = 0;
        for (var i = 0; i < 20_000; i++)
        {
            second += random.Next(20) == 0 ? random.Next(5, 300) : 1;
            var app = apps[random.Next(apps.Length)];
            Observe(
                app,
                second,
                random.Next(0, 80),
                app == Brave ? domains[random.Next(domains.Length)] : null,
                random.Next(10) == 0);
        }

        var batch = Finish();
        var counted = batch.Usage.Select(s => (s.Start, s.End))
            .Concat(batch.Idle.Select(s => (s.Start, s.End)))
            .Where(s => s.End > s.Start)
            .Order()
            .ToList();
        Assert.All(counted.Zip(counted.Skip(1)), pair => Assert.True(pair.First.End <= pair.Second.Start));
        Assert.All(batch.Usage, s => Assert.True(s.Duration >= TimeSpan.Zero));

        var browsers = batch.Usage.ToDictionary(s => s.Id);
        Assert.NotEmpty(batch.Websites);
        foreach (var visits in batch.Websites.Where(s => s.Duration > TimeSpan.Zero).GroupBy(s => s.UsageSessionId))
        {
            var browser = browsers[visits.Key];
            var ordered = visits.OrderBy(s => s.Start).ToList();
            Assert.True(ordered[0].Start >= browser.Start && ordered[^1].End <= browser.End);
            Assert.All(ordered.Zip(ordered.Skip(1)), pair => Assert.True(pair.First.End <= pair.Second.Start));
        }
    }

    private static DateTimeOffset At(int second) => Start.AddSeconds(second);

    private void Use(AppIdentity? app, int fromSecond, int toSecond, string? domain = null)
    {
        for (var second = fromSecond; second <= toSecond; second++)
        {
            Observe(app, second, idleSeconds: 0, domain);
        }
    }

    private void Idle(
        AppIdentity? app,
        int lastInputSecond,
        int fromSecond,
        int toSecond,
        bool isVideoPlaying = false,
        string? domain = null)
    {
        for (var second = fromSecond; second <= toSecond; second++)
        {
            Observe(app, second, second - lastInputSecond, domain, isVideoPlaying);
        }
    }

    private void Observe(
        AppIdentity? app, int second, int idleSeconds, string? domain = null, bool isVideoPlaying = false) =>
        _tracker.Observe(
            new ActivitySample(At(second), app, domain, TimeSpan.FromSeconds(idleSeconds), isVideoPlaying), _options);

    private SessionBatch Finish()
    {
        _tracker.Stop();
        return _tracker.TakeClosed();
    }

    private void AssertSessions(params (AppIdentity App, int From, int To)[] expected) =>
        Assert.Equal(
            expected.Select(e => (e.App, At(e.From), At(e.To))),
            Finish().Usage.Select(s => (s.App, s.Start, s.End)));
}

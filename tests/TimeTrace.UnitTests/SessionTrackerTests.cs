using TimeTrace.Core;

namespace TimeTrace.UnitTests;

public class SessionTrackerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly AppIdentity Brave = new("brave", "Brave Browser", @"C:\Apps\brave.exe");
    private static readonly AppIdentity Code = new("Code", "Visual Studio Code", @"C:\Apps\Code.exe");

    private readonly SessionTracker _tracker = new(new TrackingOptions());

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

        var sessions = Finish();
        Assert.Equal(Brave, sessions[0].App);
        Assert.Equal(TimeSpan.Zero, sessions[1].Duration);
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
    public void Random_activity_never_overlaps_or_exceeds_real_time()
    {
        var random = new Random(20261222);
        AppIdentity?[] apps = [Brave, Code, null];
        var second = 0;
        for (var i = 0; i < 5000; i++)
        {
            second += random.Next(20) == 0 ? random.Next(5, 300) : 1;
            Observe(apps[random.Next(apps.Length)], second, random.Next(0, 80));
        }

        var sessions = Finish();
        Assert.All(sessions, s => Assert.True(s.Duration >= TimeSpan.Zero));
        Assert.All(sessions.Zip(sessions.Skip(1)), pair => Assert.True(pair.First.End <= pair.Second.Start));
        Assert.True(sessions.Sum(s => s.Duration.TotalSeconds) <= second);
    }

    private void Use(AppIdentity? app, int fromSecond, int toSecond)
    {
        for (var second = fromSecond; second <= toSecond; second++)
        {
            Observe(app, second, idleSeconds: 0);
        }
    }

    private void Idle(AppIdentity? app, int lastInputSecond, int fromSecond, int toSecond)
    {
        for (var second = fromSecond; second <= toSecond; second++)
        {
            Observe(app, second, second - lastInputSecond);
        }
    }

    private void Observe(AppIdentity? app, int second, int idleSeconds) =>
        _tracker.Observe(new ActivitySample(Start.AddSeconds(second), app, TimeSpan.FromSeconds(idleSeconds)));

    private IReadOnlyList<UsageSession> Finish()
    {
        _tracker.Stop();
        return _tracker.TakeClosed();
    }

    private void AssertSessions(params (AppIdentity App, int From, int To)[] expected) =>
        Assert.Equal(
            expected.Select(e => (e.App, Start.AddSeconds(e.From), Start.AddSeconds(e.To))),
            Finish().Select(s => (s.App, s.Start, s.End)));
}

using TimeTrace.Core;

namespace TimeTrace.UnitTests;

public class TrackingServiceTests
{
    private readonly FakeClock _clock = new();
    private readonly FakeSource _source = new();
    private readonly FakeStore _store = new();
    private readonly TrackingService _service;

    public TrackingServiceTests() =>
        _service = new TrackingService(_source, _store, new TrackingOptions(), _clock);

    [Fact]
    public void Writes_are_batched()
    {
        Run(seconds: 121);

        Assert.Equal(4, _store.SaveCount);
    }

    [Fact]
    public void The_running_session_is_saved_so_a_crash_loses_little()
    {
        Run(seconds: 45);

        var session = Assert.Single(_store.Sessions.Values);
        Assert.Equal(TimeSpan.FromSeconds(30), session.Duration);
    }

    [Fact]
    public void A_failed_save_is_retried_without_losing_sessions()
    {
        var failures = 0;
        _service.SaveFailed += _ => failures++;

        _store.IsBroken = true;
        Run(seconds: 20);
        _source.App = new AppIdentity("Code", "Visual Studio Code", null);
        Run(seconds: 20);
        _store.IsBroken = false;
        Run(seconds: 30);

        Assert.Equal(1, failures);
        Assert.Equal(2, _store.Sessions.Count);
    }

    [Fact]
    public async Task Stopping_saves_the_running_session()
    {
        using var stop = new CancellationTokenSource();
        Run(seconds: 10);

        await stop.CancelAsync();
        await _service.RunAsync(stop.Token);

        Assert.Equal(TimeSpan.FromSeconds(10), Assert.Single(_store.Sessions.Values).Duration);
    }

    private void Run(int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            _service.Tick();
            _clock.Now += TimeSpan.FromSeconds(1);
        }
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow() => Now;

        public override long GetTimestamp() => Now.Ticks;
    }

    private sealed class FakeSource : IActivitySource
    {
        public AppIdentity App { get; set; } = new("brave", "Brave Browser", null);

        public AppIdentity GetForegroundApp() => App;

        public TimeSpan GetTimeSinceLastInput() => TimeSpan.Zero;
    }

    private sealed class FakeStore : ISessionStore
    {
        public bool IsBroken { get; set; }

        public int SaveCount { get; private set; }

        public Dictionary<Guid, UsageSession> Sessions { get; } = [];

        public void Save(IReadOnlyCollection<UsageSession> sessions)
        {
            if (IsBroken)
            {
                throw new IOException("Disk full");
            }

            SaveCount++;
            foreach (var session in sessions)
            {
                Sessions[session.Id] = session;
            }
        }
    }
}

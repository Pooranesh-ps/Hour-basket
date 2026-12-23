using HourBasket.Core;

namespace HourBasket.UnitTests;

internal sealed class FakeClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => Now;

    public override long GetTimestamp() => Now.Ticks;
}

internal sealed class FakeSource : IActivitySource
{
    public AppIdentity? App { get; set; }

    public TimeSpan TimeSinceLastInput { get; set; }

    public ForegroundWindow Window { get; set; }

    public AppIdentity? GetForegroundApp() => App;

    public ForegroundWindow GetForegroundWindow() => Window;

    public TimeSpan GetTimeSinceLastInput() => TimeSinceLastInput;

    public bool IsVideoPlaying() => false;
}

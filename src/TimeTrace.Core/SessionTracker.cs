namespace TimeTrace.Core;

/// <summary>
/// Turns a stream of samples into sessions that never overlap. It does no I/O and reads no clock,
/// so every rule can be tested with made-up times.
/// </summary>
public sealed class SessionTracker(TrackingOptions options)
{
    // A bigger backwards jump is a deliberate clock change rather than a routine time sync.
    private static readonly TimeSpan ClockChangeThreshold = TimeSpan.FromMinutes(5);

    private readonly List<UsageSession> _closed = [];
    private DateTimeOffset? _lastSampleTime;

    /// <summary>The running session, ending at the latest sample.</summary>
    public UsageSession? Current { get; private set; }

    public void Observe(ActivitySample sample)
    {
        if (_lastSampleTime is { } last)
        {
            if (sample.Time < last)
            {
                if (last - sample.Time < ClockChangeThreshold)
                {
                    // Wait for the clock to catch up, so new time can't overlap time already counted.
                    return;
                }

                CloseCurrent();
            }
            else if (sample.Time - last > options.MaxSampleGap)
            {
                CloseCurrent();
            }
        }

        _lastSampleTime = sample.Time;

        if (sample.TimeSinceLastInput >= options.IdleThreshold)
        {
            // The user left at their last input, not when the threshold was reached.
            TrimCurrent(sample.Time - sample.TimeSinceLastInput);
            CloseCurrent();
            return;
        }

        if (Current is not null)
        {
            Current = Current with { End = sample.Time };
        }

        if (sample.ForegroundApp is not { } app)
        {
            CloseCurrent();
        }
        else if (Current is null || !Current.App.IsSameApp(app))
        {
            CloseCurrent();
            Current = new UsageSession(Guid.NewGuid(), app, sample.Time, sample.Time);
        }
    }

    /// <summary>Ends the running session at the latest sample, for example when tracking stops.</summary>
    public void Stop() => CloseCurrent();

    /// <summary>Returns the sessions closed since the last call.</summary>
    public IReadOnlyList<UsageSession> TakeClosed()
    {
        UsageSession[] closed = [.. _closed];
        _closed.Clear();
        return closed;
    }

    private void TrimCurrent(DateTimeOffset end)
    {
        if (Current is null || end >= Current.End)
        {
            return;
        }

        Current = Current with { End = end > Current.Start ? end : Current.Start };
    }

    private void CloseCurrent()
    {
        if (Current is null)
        {
            return;
        }

        _closed.Add(Current);
        Current = null;
    }
}

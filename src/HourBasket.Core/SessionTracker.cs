namespace HourBasket.Core;

/// <summary>
/// Turns a stream of samples into sessions that never overlap. It does no I/O and reads no clock,
/// so every rule can be tested with made-up times.
/// </summary>
public sealed class SessionTracker
{
    // A bigger backwards jump is a deliberate clock change rather than a routine time sync.
    private static readonly TimeSpan ClockChangeThreshold = TimeSpan.FromMinutes(5);

    private readonly List<UsageSession> _closedUsage = [];
    private readonly List<WebsiteSession> _closedWebsites = [];
    private readonly List<IdleSession> _closedIdle = [];

    private UsageSession? _usage;
    private WebsiteSession? _website;
    private IdleSession? _idle;

    private DateTimeOffset? _lastSample;
    private DateTimeOffset _activeUntil = DateTimeOffset.MinValue;

    // Nothing before this moment may be counted again.
    private DateTimeOffset _countedUntil = DateTimeOffset.MinValue;

    public bool IsIdle => _idle is not null;

    public AppIdentity? CurrentApp => _usage?.App;

    public string? CurrentDomain => _website?.Domain;

    public void Observe(ActivitySample sample, TrackingOptions options)
    {
        var now = sample.Time;
        if (_lastSample is { } last && now < last)
        {
            if (last - now < ClockChangeThreshold)
            {
                // Wait for the clock to catch up, so new time can't overlap time already counted.
                return;
            }

            Stop();
            _activeUntil = DateTimeOffset.MinValue;
        }
        else if (_lastSample is { } previous && now - previous > options.MaxSampleGap)
        {
            Stop();
        }

        if (_lastSample is null)
        {
            _countedUntil = now;
        }

        _lastSample = now;
        UpdateLastActivity(sample, options);

        if (now - _activeUntil >= options.IdleThreshold)
        {
            ObserveIdle(now);
        }
        else
        {
            ObserveActive(sample);
        }
    }

    /// <summary>Ends every running session at the latest sample. The next sample starts afresh.</summary>
    public void Stop()
    {
        CloseUsage();
        CloseIdle();
        _lastSample = null;
    }

    /// <summary>Forgets everything that has not been taken yet, for when the history is cleared.</summary>
    public void Discard()
    {
        Stop();
        TakeClosed();
    }

    /// <summary>Returns the sessions closed since the last call.</summary>
    public SessionBatch TakeClosed()
    {
        var batch = new SessionBatch([.. _closedUsage], [.. _closedWebsites], [.. _closedIdle]);
        _closedUsage.Clear();
        _closedWebsites.Clear();
        _closedIdle.Clear();
        return batch;
    }

    /// <summary>Returns the running sessions as they stand at the latest sample.</summary>
    public SessionBatch GetRunning() => new(
        _usage is null ? [] : [_usage],
        _website is null ? [] : [_website],
        _idle is null ? [] : [_idle]);

    private void UpdateLastActivity(ActivitySample sample, TrackingOptions options)
    {
        var isWatching = sample.IsVideoPlaying
            && options.CountVideoAsActive
            && sample.ForegroundApp is not null
            && sample.TimeSinceLastInput < options.MaxVideoWithoutInput;
        var active = isWatching ? sample.Time : sample.Time - sample.TimeSinceLastInput;
        if (active > _activeUntil)
        {
            _activeUntil = active;
        }
    }

    private void ObserveIdle(DateTimeOffset now)
    {
        // The user left at their last activity, not when the threshold was reached.
        TrimRunning(_activeUntil);
        CloseUsage();

        if (_idle is null)
        {
            var start = _activeUntil > _countedUntil ? _activeUntil : _countedUntil;
            _idle = new IdleSession(Guid.NewGuid(), start, now);
        }

        _idle = _idle with { End = now };
    }

    private void ObserveActive(ActivitySample sample)
    {
        var now = sample.Time;
        if (_idle is not null)
        {
            _idle = _idle with { End = now };
            CloseIdle();
        }

        // Time since the previous sample belongs to whatever was in front until now.
        _usage = _usage is null ? null : _usage with { End = now };
        _website = _website is null ? null : _website with { End = now };

        if (sample.ForegroundApp is not { } app)
        {
            CloseUsage();
            return;
        }

        if (_usage is null || !_usage.App.IsSameApp(app))
        {
            CloseUsage();
            _usage = new UsageSession(Guid.NewGuid(), app, now, now);
        }

        if (_website?.Domain != sample.Domain)
        {
            CloseWebsite();
            _website = sample.Domain is null
                ? null
                : new WebsiteSession(Guid.NewGuid(), _usage.Id, sample.Domain, now, now);
        }
    }

    private void TrimRunning(DateTimeOffset end)
    {
        if (_usage is not null && end < _usage.End)
        {
            _usage = _usage with { End = end > _usage.Start ? end : _usage.Start };
        }

        if (_website is not null && end < _website.End)
        {
            _website = _website with { End = end > _website.Start ? end : _website.Start };
        }
    }

    private void CloseUsage()
    {
        CloseWebsite();
        if (_usage is not null)
        {
            _closedUsage.Add(_usage);
            _countedUntil = _usage.End;
            _usage = null;
        }
    }

    private void CloseWebsite()
    {
        if (_website is not null)
        {
            _closedWebsites.Add(_website);
            _website = null;
        }
    }

    private void CloseIdle()
    {
        if (_idle is not null)
        {
            _closedIdle.Add(_idle);
            _countedUntil = _idle.End;
            _idle = null;
        }
    }
}

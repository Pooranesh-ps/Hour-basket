namespace TimeTrace.Core;

/// <summary>
/// Samples activity, applies the user's pause and exclusions, and saves sessions in batches.
/// Call it from one thread only.
/// </summary>
public sealed class TrackingService(
    IActivitySource source,
    ISessionStore store,
    BrowserTabs browsers,
    TrackingOptions options,
    TimeProvider clock)
{
    private readonly SessionTracker _tracker = new();
    private readonly Dictionary<Guid, UsageSession> _unsavedUsage = [];
    private readonly Dictionary<Guid, WebsiteSession> _unsavedWebsites = [];
    private readonly Dictionary<Guid, IdleSession> _unsavedIdle = [];

    private long _lastSave = clock.GetTimestamp();

    /// <summary>Raised when a save fails. The sessions are kept and retried at the next save.</summary>
    public event Action<Exception>? SaveFailed;

    public TrackingOptions Options { get; private set; } = options;

    public bool IsIdle => _tracker.IsIdle;

    public AppIdentity? CurrentApp => _tracker.CurrentApp;

    /// <summary>Takes one sample, and saves if a save is due.</summary>
    public void Tick()
    {
        if (Options.IsPaused)
        {
            return;
        }

        Observe();
        if (clock.GetElapsedTime(_lastSave) >= Options.SaveInterval)
        {
            Save();
        }
    }

    /// <summary>Applies changed settings. Time up to now is counted under the old ones.</summary>
    public void ApplyOptions(TrackingOptions options)
    {
        Tick();
        Options = options;
        if (options.IsPaused)
        {
            Stop();
        }
        else
        {
            Tick();
        }
    }

    /// <summary>
    /// Ends the running sessions and saves them, for when the computer locks or sleeps or the
    /// tracker closes. The next <see cref="Tick"/> starts new ones.
    /// </summary>
    public void Stop()
    {
        if (!Options.IsPaused)
        {
            Observe();
        }

        _tracker.Stop();
        Save();
    }

    /// <summary>Drops everything not yet saved, for when the history is cleared.</summary>
    public void Discard()
    {
        _tracker.Discard();
        _unsavedUsage.Clear();
        _unsavedWebsites.Clear();
        _unsavedIdle.Clear();
    }

    public void Save()
    {
        _lastSave = clock.GetTimestamp();
        Collect(_tracker.TakeClosed());
        Collect(_tracker.GetRunning());

        var batch = new SessionBatch(_unsavedUsage.Values, _unsavedWebsites.Values, _unsavedIdle.Values);
        if (batch.IsEmpty)
        {
            return;
        }

        try
        {
            store.Save(batch);
        }
        catch (Exception exception)
        {
            SaveFailed?.Invoke(exception);
            return;
        }

        _unsavedUsage.Clear();
        _unsavedWebsites.Clear();
        _unsavedIdle.Clear();
    }

    private void Observe()
    {
        var app = source.GetForegroundApp();
        if (app is not null && Options.ExcludedProcesses.Contains(app.ProcessName))
        {
            app = null;
        }

        var domain = app is null ? null : browsers.GetDomain(app.ProcessName);
        if (domain is not null && Domains.IsExcluded(domain, Options.ExcludedDomains))
        {
            domain = null;
        }

        _tracker.Observe(
            new ActivitySample(
                clock.GetUtcNow(),
                app,
                domain,
                source.GetTimeSinceLastInput(),
                source.IsVideoPlaying()),
            Options);
    }

    private void Collect(SessionBatch batch)
    {
        foreach (var session in batch.Usage)
        {
            _unsavedUsage[session.Id] = session;
        }

        foreach (var session in batch.Websites)
        {
            _unsavedWebsites[session.Id] = session;
        }

        foreach (var session in batch.Idle)
        {
            _unsavedIdle[session.Id] = session;
        }
    }
}

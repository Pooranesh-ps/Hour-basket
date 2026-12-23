namespace HourBasket.Core;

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
    private (long Window, string Domain)? _lastWebsite;
    private readonly SessionTracker _tracker = new();
    private readonly Dictionary<Guid, UsageSession> _unsavedUsage = [];
    private readonly Dictionary<Guid, WebsiteSession> _unsavedWebsites = [];
    private readonly Dictionary<Guid, IdleSession> _unsavedIdle = [];

    private long _lastSave = clock.GetTimestamp();

    /// <summary>Raised when a save fails. The sessions are kept and retried at the next save.</summary>
    public event Action<Exception>? SaveFailed;

    /// <summary>Raised after a routine save, when totals read from the store are up to date.</summary>
    public event Action? Saved;

    public TrackingOptions Options { get; private set; } = options;

    public bool IsIdle => _tracker.IsIdle;

    public AppIdentity? CurrentApp => _tracker.CurrentApp;

    public string? CurrentDomain => _tracker.CurrentDomain;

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
            Saved?.Invoke();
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

        var domain = app is null ? null : GetDomain(app);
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

    /// <summary>
    /// A browser's own prompts, such as "Save password?", take the focus from its window, so the
    /// extension reports no website. The page is still in view, so it keeps counting.
    /// </summary>
    private string? GetDomain(AppIdentity app)
    {
        var window = source.GetForegroundWindow();
        if (browsers.GetDomain(app.ProcessName) is { } domain)
        {
            _lastWebsite = (window.OwnerId, domain);
            return domain;
        }

        return window.IsPrompt && _lastWebsite?.Window == window.OwnerId && browsers.IsConnected(app.ProcessName)
            ? _lastWebsite?.Domain
            : null;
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

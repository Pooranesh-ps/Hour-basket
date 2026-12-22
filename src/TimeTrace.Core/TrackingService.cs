namespace TimeTrace.Core;

/// <summary>Samples activity on a timer and saves the resulting sessions in batches.</summary>
public sealed class TrackingService(
    IActivitySource source,
    ISessionStore store,
    TrackingOptions options,
    TimeProvider clock)
{
    private readonly SessionTracker _tracker = new(options);
    private readonly Dictionary<Guid, UsageSession> _unsaved = [];
    private long? _lastSaveTimestamp;

    /// <summary>Raised when a save fails. The sessions are kept and retried at the next save.</summary>
    public event Action<Exception>? SaveFailed;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(options.SampleInterval, clock);
        try
        {
            do
            {
                Tick();
            }
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopping is the normal way out.
        }
        finally
        {
            _tracker.Stop();
            Save();
        }
    }

    /// <summary>Takes one sample, and saves if a save is due.</summary>
    public void Tick()
    {
        _tracker.Observe(new ActivitySample(
            clock.GetUtcNow(),
            source.GetForegroundApp(),
            source.GetTimeSinceLastInput()));

        _lastSaveTimestamp ??= clock.GetTimestamp();
        if (clock.GetElapsedTime(_lastSaveTimestamp.Value) >= options.SaveInterval)
        {
            Save();
        }
    }

    private void Save()
    {
        _lastSaveTimestamp = clock.GetTimestamp();

        foreach (var session in _tracker.TakeClosed())
        {
            _unsaved[session.Id] = session;
        }

        if (_tracker.Current is { } current)
        {
            _unsaved[current.Id] = current;
        }

        if (_unsaved.Count == 0)
        {
            return;
        }

        try
        {
            store.Save(_unsaved.Values);
            _unsaved.Clear();
        }
        catch (Exception exception)
        {
            SaveFailed?.Invoke(exception);
        }
    }
}

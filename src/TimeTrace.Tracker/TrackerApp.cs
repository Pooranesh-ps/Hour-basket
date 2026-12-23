using System.Diagnostics;
using System.IO.Pipes;
using TimeTrace.Core;
using TimeTrace.Core.Messaging;
using TimeTrace.Database;
using TimeTrace.Tracking;

namespace TimeTrace.Tracker;

/// <summary>Connects Windows events, the browser hosts, the dashboard and the tray icon to the tracking service.</summary>
internal sealed class TrackerApp : ITrackerRequestHandler, IDisposable
{
    private const nuint SampleTimer = 1;

    // Changes of app and website arrive as events. The timer only has to notice idling, input after
    // idling, and window changes Windows did not announce.
    private const uint ActiveInterval = 5000;
    private const uint IdleInterval = 1000;

    private readonly MessageWindow _window;
    private readonly TrayIcon _tray;
    private readonly UsageDatabase _database;
    private readonly TrackingService _service;
    private readonly BrowserTabs _browsers = new();
    private readonly Log _log;
    private readonly uint _taskbarCreated = NativeMethods.RegisterWindowMessageW("TaskbarCreated");

    // The computer is locked or asleep.
    private bool _isAway;
    private uint _timerInterval;

    public TrackerApp(UsageDatabase database, Log log)
    {
        _database = database;
        _log = log;
        _window = new MessageWindow();
        _window.Failed += exception => _log.Error("Unexpected error.", exception);
        _window.ForegroundChanged += Sample;
        _window.MessageReceived += OnMessage;

        _tray = new TrayIcon(_window.Handle);
        _tray.OpenRequested += OpenDashboard;
        _tray.PauseToggled += TogglePause;
        _tray.QuitRequested += MessageWindow.Quit;

        _service = new TrackingService(
            new WindowsActivitySource(), database, _browsers, database.LoadTrackingOptions(), TimeProvider.System);
        _service.SaveFailed += exception => _log.Error("Could not save. It will be tried again.", exception);
    }

    public void Run()
    {
        UpdateTip();
        Sample();
        MessageWindow.Run();
        if (!_isAway)
        {
            _service.Stop();
        }
    }

    public void Dispose()
    {
        _tray.Dispose();
        _window.Dispose();
    }

    public void OnConnected(int connectionId, NamedPipeServerStream pipe)
    {
        if (NativeMethods.GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var client)
            && BrowserIdentity.Find(client) is { } browser)
        {
            _window.Post(() => _browsers.Connect(connectionId, browser));
        }
    }

    public Task<TrackerStatus> HandleAsync(int connectionId, TrackerRequest request)
    {
        var result = new TaskCompletionSource<TrackerStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        var received = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _window.Post(() =>
        {
            try
            {
                var begun = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                Handle(connectionId, request);
                if (request.Type == RequestType.Tab) { _log.Error($"TRACE tab {request.Domain} received {received} handled {begun} done {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}"); }
            }
            finally
            {
                result.SetResult(GetStatus());
            }
        });
        return result.Task;
    }

    public void OnDisconnected(int connectionId) => _window.Post(() =>
    {
        _browsers.Disconnect(connectionId);
        Sample();
    });

    private void Handle(int connectionId, TrackerRequest request)
    {
        switch (request.Type)
        {
            case RequestType.Tab:
                if (_browsers.Update(connectionId, request.Sequence, Domains.Normalize(request.Domain)))
                {
                    Sample();
                }

                break;
            case RequestType.Save:
                Sample();
                _service.Save();
                break;
            case RequestType.Reload:
                Reload();
                break;
            case RequestType.Clear:
                _service.Discard();
                _database.ClearHistory();
                Sample();
                break;
            case RequestType.Quit:
                MessageWindow.Quit();
                break;
        }
    }

    private TrackerStatus GetStatus() => new(
        _service.Options.IsPaused, _service.IsIdle, _service.CurrentApp?.DisplayName, _browsers.ConnectedBrowsers);

    private void OnMessage(uint message, nuint wParam, nint lParam)
    {
        switch (message)
        {
            case NativeMethods.WmTimer when wParam == SampleTimer:
                Sample();
                break;
            case NativeMethods.WmPowerBroadcast when wParam == NativeMethods.PowerSuspend:
            case NativeMethods.WmSessionChange when wParam
                is NativeMethods.SessionLock
                or NativeMethods.SessionConsoleDisconnect
                or NativeMethods.SessionRemoteDisconnect:
                Leave();
                break;
            case NativeMethods.WmPowerBroadcast when wParam == NativeMethods.PowerResumeAutomatic:
            case NativeMethods.WmSessionChange when wParam
                is NativeMethods.SessionUnlock
                or NativeMethods.SessionConsoleConnect
                or NativeMethods.SessionRemoteConnect:
                Return();
                break;
            case NativeMethods.WmEndSession when wParam != 0:
                // Windows is closing. The process can end at any moment after this returns.
                Leave();
                break;
            case TrayIcon.CallbackMessage:
                _tray.OnCallback(lParam, _service.Options.IsPaused);
                break;
            default:
                if (message == _taskbarCreated)
                {
                    _tray.Add();
                }

                break;
        }
    }

    private void Sample()
    {
        if (!_isAway)
        {
            var clock = Stopwatch.StartNew();
            _service.Tick();
            if (clock.ElapsedMilliseconds > 100) { _log.Error($"TRACE slow tick {clock.ElapsedMilliseconds} ms until {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}"); }
        }

        SetTimer(_isAway || _service.Options.IsPaused ? 0
            : _service.IsIdle || _service.CurrentApp is null ? IdleInterval
            : ActiveInterval);
    }

    /// <summary>Restarting a timer delays it, so it is only touched when the interval changes.</summary>
    private void SetTimer(uint interval)
    {
        if (interval == _timerInterval)
        {
            return;
        }

        _timerInterval = interval;
        if (interval == 0)
        {
            NativeMethods.KillTimer(_window.Handle, SampleTimer);
        }
        else
        {
            NativeMethods.SetCoalescableTimer(_window.Handle, SampleTimer, interval, 0, interval / 5);
        }
    }

    private void Leave()
    {
        if (!_isAway)
        {
            _service.Stop();
            _isAway = true;
            Sample();
        }
    }

    private void Return()
    {
        // Waking up does not mean unlocking. If the lock screen is still there, it is not counted.
        _isAway = false;
        Sample();
    }

    private void TogglePause()
    {
        var settings = _database.LoadSettings();
        _database.SaveSettings(settings with { IsPaused = !settings.IsPaused });
        Reload();
    }

    private void Reload()
    {
        var options = _database.LoadTrackingOptions();
        if (_isAway)
        {
            Return();
        }

        _service.ApplyOptions(options);
        Sample();
        UpdateTip();
    }

    private void UpdateTip() =>
        _tray.SetTip(_service.Options.IsPaused ? "TimeTrace: paused" : "TimeTrace: tracking");

    private void OpenDashboard()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TimeTrace.exe");
        if (!File.Exists(path))
        {
            _log.Error("The dashboard was not found next to the tracker.");
            return;
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = false })?.Dispose();
    }
}

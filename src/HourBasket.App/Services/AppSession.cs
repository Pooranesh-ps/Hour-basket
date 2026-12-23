using System.Diagnostics;
using System.Globalization;
using HourBasket.Core;
using HourBasket.Core.Messaging;
using HourBasket.Database;
using HourBasket.Presentation;

namespace HourBasket.App.Services;

/// <summary>Everything the pages share: the database, the tracker and the settings.</summary>
public sealed partial class AppSession(AppPaths paths) : IDisposable
{
    private readonly SemaphoreSlim _databaseLock = new(1, 1);
    private readonly TrackerClient _tracker = new(paths.PipeName);
    private UsageDatabase? _database;
    private UsageService? _usage;

    /// <summary>Raised after the tracker's status is read.</summary>
    public event Action? StatusChanged;

    public AppPaths Paths => paths;

    /// <summary>The tracker's latest status, or null when it is not running.</summary>
    public TrackerStatus? Status { get; private set; }

    public UserSettings Settings { get; private set; } = new();

    public async Task StartAsync()
    {
        await EarlierHistory.BringAsync(paths);
        await StartTrackerAsync();
        await Task.Run(() =>
        {
            Directory.CreateDirectory(paths.DataFolder);
            _database = new UsageDatabase(paths.DatabasePath);
            _usage = new UsageService(
                _database,
                TimeProvider.System,
                TimeZoneInfo.Local,
                CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
        });
        Settings = await QueryAsync((database, _) => database.LoadSettings());
    }

    /// <summary>Starts the tracker if it is not running, and waits until it answers.</summary>
    public async Task StartTrackerAsync()
    {
        await SendAsync(RequestType.Status);
        var path = Path.Combine(AppContext.BaseDirectory, "HourBasket.Tracker.exe");
        if (Status is not null || !File.Exists(path))
        {
            return;
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = false })?.Dispose();
        for (var attempt = 0; attempt < 5 && Status is null; attempt++)
        {
            await SendAsync(RequestType.Status);
        }
    }

    /// <summary>Asks the tracker to write what it has, so the next query includes the last seconds.</summary>
    public Task SaveTrackerAsync() => SendAsync(RequestType.Save);

    /// <summary>Runs database work away from the interface, one piece at a time.</summary>
    public async Task<T> QueryAsync<T>(Func<UsageDatabase, UsageService, T> query)
    {
        await _databaseLock.WaitAsync();
        try
        {
            return await Task.Run(() => query(_database!, _usage!));
        }
        finally
        {
            _databaseLock.Release();
        }
    }

    public Task<T> QueryAsync<T>(Func<UsageService, T> query) => QueryAsync((_, usage) => query(usage));

    public async Task SaveSettingsAsync(Func<UserSettings, UserSettings> change)
    {
        Settings = await QueryAsync((database, _) =>
        {
            // Pause can also be changed from the tray icon, so start from what is stored.
            var settings = change(database.LoadSettings());
            database.SaveSettings(settings);
            return settings;
        });
        await SendAsync(RequestType.Reload);
    }

    /// <summary>Changes exclusions or limits, and tells the tracker.</summary>
    public async Task ChangeRulesAsync(Action<UsageDatabase> change)
    {
        await QueryAsync((database, _) =>
        {
            change(database);
            return true;
        });
        await SendAsync(RequestType.Reload);
    }

    public async Task ClearHistoryAsync()
    {
        // The tracker holds the running session, so it does the clearing. Without it, do it here.
        await SendAsync(RequestType.Clear);
        if (Status is null)
        {
            await QueryAsync((database, _) =>
            {
                database.ClearHistory();
                return true;
            });
        }
    }

    public void Dispose()
    {
        _database?.Dispose();
        _databaseLock.Dispose();
    }

    private async Task SendAsync(RequestType type)
    {
        Status = await _tracker.SendAsync(type);
        StatusChanged?.Invoke();
    }
}

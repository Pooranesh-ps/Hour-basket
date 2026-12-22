using TimeTrace.Core;
using TimeTrace.Database;
using TimeTrace.Tracking;

var folder = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TimeTrace");
Directory.CreateDirectory(folder);
var databasePath = Path.Combine(folder, "timetrace.db");

switch (args)
{
    case ["track"]:
        return await TrackAsync();
    case ["report"]:
        Report();
        return 0;
    default:
        Console.Error.WriteLine("Usage: timetrace track | report");
        return 1;
}

async Task<int> TrackAsync()
{
    // Two trackers running together would count the same time twice.
    using var singleInstance = new Mutex(initiallyOwned: false, @"Local\TimeTrace.Tracker", out var isFirst);
    if (!isFirst)
    {
        Console.Error.WriteLine("TimeTrace is already tracking.");
        return 1;
    }

    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        stop.Cancel();
    };

    using var database = new UsageDatabase(databasePath);
    var service = new TrackingService(
        new WindowsActivitySource(), database, new TrackingOptions(), TimeProvider.System);
    service.SaveFailed += e => Console.Error.WriteLine($"Could not save, will retry: {e.Message}");

    Console.WriteLine($"Tracking. Data is saved to {databasePath}. Press Ctrl+C to stop.");
    await service.RunAsync(stop.Token);
    return 0;
}

void Report()
{
    using var database = new UsageDatabase(databasePath);
    var (start, end) = LocalDay.ToUtcRange(DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);
    var usage = database.GetUsage(start, end);
    var total = TimeSpan.FromTicks(usage.Sum(app => app.Duration.Ticks));

    Console.WriteLine($"Today: {Format(total)}");
    foreach (var app in usage)
    {
        Console.WriteLine($"  {Format(app.Duration),10}  {app.DisplayName}");
    }
}

static string Format(TimeSpan time) => $"{(int)time.TotalHours}h {time.Minutes:00}m {time.Seconds:00}s";

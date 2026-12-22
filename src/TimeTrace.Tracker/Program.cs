using TimeTrace.Core;
using TimeTrace.Core.Messaging;
using TimeTrace.Database;
using TimeTrace.Tracker;

var paths = AppPaths.ForCurrentUser();

// Two trackers running together would count the same time twice.
using var singleInstance = new Mutex(initiallyOwned: false, $@"Local\{paths.PipeName}", out var isFirst);
if (!isFirst)
{
    return;
}

Directory.CreateDirectory(paths.DataFolder);
var log = new Log(paths.LogPath);
try
{
    var (database, damagedCopy) = UsageDatabase.OpenOrRecover(paths.DatabasePath, DateTimeOffset.UtcNow);
    using (database)
    {
        if (damagedCopy is not null)
        {
            log.Error($"The database was damaged. It was moved to {damagedCopy} and a new one was started.");
        }

        using var app = new TrackerApp(database, log);
        var server = new TrackerServer(paths.PipeName, app);
        server.Start();
        app.Run();

        // The loop has ended, so nothing can answer requests any more. Closing the process ends them.
    }
}
catch (Exception exception)
{
    log.Error("The tracker had to close.", exception);
    throw;
}

using TimeTrace.Core;
using TimeTrace.Core.Messaging;
using TimeTrace.Database;
using TimeTrace.Tracker;

var paths = AppPaths.ForCurrentUser();

// The installer uses this to replace or remove the files of a running tracker.
if (args is ["--quit"])
{
    await Shutdown.RunAsync(paths);
    return;
}

// Two trackers running together would count the same time twice.
using var singleInstance = new Mutex(initiallyOwned: false, paths.MutexName, out var isFirst);
if (!isFirst)
{
    return;
}

Efficiency.Enable();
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

        try
        {
            PackagedBrowserRegistration.Apply();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log.Error("Could not register the browser connection.", exception);
        }

        using var app = new TrackerApp(database, log);
        var server = new TrackerServer(paths.PipeName, app);
        server.Start();
        if (PackageIdentity.FamilyName is not null)
        {
            var sockets = new BrowserSocketServer(app, BrowserSocketServer.DefaultPorts);
            sockets.Start();
            if (sockets.Port is null)
            {
                log.Error("Browsers can't connect, because other programs use every port.");
            }
        }

        app.Run();

        // The loop has ended, so nothing can answer requests any more. Closing the process ends them.
    }
}
catch (Exception exception)
{
    log.Error("The tracker had to close.", exception);
    throw;
}

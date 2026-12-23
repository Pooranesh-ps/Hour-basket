using System.Diagnostics;

namespace HourBasket.Core.Messaging;

/// <summary>Asks the running tracker to save and close, and waits until it has.</summary>
public static class Shutdown
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    public static async Task RunAsync(AppPaths paths)
    {
        await new TrackerClient(paths.PipeName).SendAsync(RequestType.Quit);

        // The tracker holds this for as long as it runs.
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < Limit && Mutex.TryOpenExisting(paths.MutexName, out var running))
        {
            running.Dispose();
            await Task.Delay(100);
        }
    }
}

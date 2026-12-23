using System.Diagnostics;
using System.Runtime.InteropServices;
using HourBasket.Core;
using HourBasket.Core.Messaging;
using HourBasket.Database;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace HourBasket.DesktopTests;

/// <summary>Runs the published programs against a temporary data folder.</summary>
internal sealed class Installation : IDisposable
{
    private readonly List<Process> _processes = [];

    public Installation()
    {
        Paths = new AppPaths(Directory.CreateTempSubdirectory("hourbasket-desktop-").FullName);
        Client = new TrackerClient(Paths.PipeName);
    }

    public static string AppFolder { get; } =
        Environment.GetEnvironmentVariable("HOURBASKET_APP") ?? FindInRepository(Path.Combine("dist", "app"));

    /// <summary>The build under test runs from a package, which browsers connect to without a browser host.</summary>
    public static bool IsPackaged { get; } = Environment.GetEnvironmentVariable("HOURBASKET_PACKAGED") == "1";

    public static string ExtensionsFolder { get; } = Path.Combine(
        IsPackaged ? FindInRepository(Path.Combine("dist", "app")) : AppFolder, "extensions");

    public AppPaths Paths { get; }

    public TrackerClient Client { get; }

    public static string FindInRepository(string path)
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "HourBasket.slnx")))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new DirectoryNotFoundException("Not in the repository.");
        }

        return Path.Combine(folder, path);
    }

    public Process Start(string file, params string[] arguments)
    {
        var path = File.Exists(Path.Combine(AppFolder, file)) ? Path.Combine(AppFolder, file) : file;
        var start = new ProcessStartInfo(path, arguments) { UseShellExecute = false };
        start.Environment[AppPaths.DataFolderVariable] = Paths.DataFolder;
        var process = Process.Start(start)!;
        _processes.Add(process);
        return process;
    }

    public async Task<Process> StartTrackerAsync()
    {
        var tracker = Start("HourBasket.Tracker.exe");
        Assert.NotNull(await WaitForAsync(() => Client.SendAsync(RequestType.Status), "the tracker to answer"));
        return tracker;
    }

    public UsageDatabase OpenDatabase() => new(Paths.DatabasePath);

    private const int AutomationTimeout = unchecked((int)0x80131505);

    public static async Task<T> WaitForAsync<T>(Func<Task<T?>> check, string what, int seconds = 30)
        where T : class
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(seconds))
        {
            try
            {
                if (await check() is { } result)
                {
                    return result;
                }
            }
            catch (COMException problem) when (problem.HResult == AutomationTimeout)
            {
                // Some window on the desktop was too busy to answer, for example a browser that is starting.
                Console.WriteLine($"Windows was too slow to answer while waiting for {what}.");
            }

            await Task.Delay(200);
        }

        throw new TimeoutException($"Timed out waiting for {what}.");
    }

    /// <summary>Prints a measurement, and keeps it when a results folder is set.</summary>
    public static async Task ReportAsync(string name, string text)
    {
        Console.WriteLine(text);
        if (Environment.GetEnvironmentVariable("HOURBASKET_RESULTS") is { } results)
        {
            await File.AppendAllTextAsync(Path.Combine(results, $"{name}-resources.txt"), text + Environment.NewLine);
        }
    }

    public void Dispose()
    {
        // A tracker that is killed leaves its icon in the taskbar, so it is asked to close first.
        Client.SendAsync(RequestType.Quit).GetAwaiter().GetResult();
        Thread.Sleep(300);

        foreach (var process in _processes)
        {
            if (process.HasExited)
            {
                Console.WriteLine($"Process {process.Id} had closed with code {process.ExitCode:X}.");
            }
            else
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(10_000);
            }

            process.Dispose();
        }

        // The dashboard can have started a tracker of its own, which outlives it.
        Client.SendAsync(RequestType.Quit).GetAwaiter().GetResult();

        foreach (var log in new[] { Paths.LogPath, Paths.DashboardLogPath }.Where(File.Exists))
        {
            Console.WriteLine($"{Path.GetFileName(log)}: {File.ReadAllText(log)}");
        }
    }
}

using System.Diagnostics;

namespace HourBasket.DesktopTests;

/// <summary>What a program used while something happened.</summary>
internal sealed record Usage(double CpuPercent, double WorkingSetMegabytes, double PrivateMegabytes, int Threads)
{
    public static async Task<Usage> MeasureAsync(Process process, Func<Task> work)
    {
        process.Refresh();
        var cpu = process.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        await work();
        process.Refresh();
        return new Usage(
            100 * (process.TotalProcessorTime - cpu) / clock.Elapsed / Environment.ProcessorCount,
            process.WorkingSet64 / 1024.0 / 1024,
            process.PrivateMemorySize64 / 1024.0 / 1024,
            process.Threads.Count);
    }

    public override string ToString() => FormattableString.Invariant(
        $"CPU {CpuPercent:0.000}% of all cores, working set {WorkingSetMegabytes:0.0} MB, private memory {PrivateMegabytes:0.0} MB, {Threads} threads");
}

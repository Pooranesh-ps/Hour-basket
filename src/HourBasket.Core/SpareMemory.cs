namespace HourBasket.Core;

/// <summary>
/// Gives unused memory back early. Left alone, .NET waits until several megabytes of it have piled up,
/// which costs more than it saves in a program that runs all day and keeps very little.
/// </summary>
public static class SpareMemory
{
    private const long Allowance = 1024 * 1024;

    private static long _allocated;

    /// <summary>Call it after each piece of work, always in the same order. Mostly it only compares two numbers.</summary>
    public static void Release()
    {
        if (GC.GetTotalAllocatedBytes() - _allocated < Allowance)
        {
            return;
        }

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        _allocated = GC.GetTotalAllocatedBytes();
    }
}

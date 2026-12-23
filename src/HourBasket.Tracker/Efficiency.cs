namespace HourBasket.Tracker;

internal static unsafe class Efficiency
{
    /// <summary>
    /// Asks Windows to run this process on its most efficient cores and clock speeds. Nothing the
    /// tracker does is urgent. Versions of Windows without this simply refuse, which is harmless.
    /// </summary>
    public static void Enable()
    {
        var state = new NativeMethods.PowerThrottlingState
        {
            Version = 1,
            ControlMask = NativeMethods.PowerThrottlingExecutionSpeed,
            StateMask = NativeMethods.PowerThrottlingExecutionSpeed,
        };
        NativeMethods.SetProcessInformation(
            NativeMethods.GetCurrentProcess(),
            NativeMethods.ProcessPowerThrottling,
            &state,
            (uint)sizeof(NativeMethods.PowerThrottlingState));
    }
}

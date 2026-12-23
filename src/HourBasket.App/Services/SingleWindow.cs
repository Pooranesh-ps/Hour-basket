using System.Runtime.InteropServices;
using HourBasket.Core;

namespace HourBasket.App.Services;

/// <summary>Allows one window for each data folder. Starting the app again calls the open window.</summary>
/// <remarks>
/// The Windows App SDK's AppInstance does the same, but its FindOrRegisterForKey fails now and then with
/// 0x8000FFFF when another copy starts or closes at the same moment, and then the app doesn't open.
/// </remarks>
internal sealed partial class SingleWindow : IDisposable
{
    private const int AnyProcess = -1;

    // Its name exists for as long as a process has it open, so nothing is left behind after a crash.
    private readonly EventWaitHandle _called;
    private RegisteredWaitHandle? _waiting;

    private SingleWindow(EventWaitHandle called) => _called = called;

    /// <returns>Null if a window is already open. That window was called to the front.</returns>
    public static SingleWindow? OpenOrCall(AppPaths paths)
    {
        var called = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{paths.PipeName}-window", out var isFirst);
        if (isFirst)
        {
            return new SingleWindow(called);
        }

        // Only the program that the user just started may bring a window to the front, so it passes that on.
        AllowSetForegroundWindow(AnyProcess);
        called.Set();
        called.Dispose();
        return null;
    }

    /// <summary>Runs on another thread each time the app is started again, also if that was before this call.</summary>
    public void OnCalled(Action action) => _waiting = ThreadPool.RegisterWaitForSingleObject(
        _called, (_, _) => action(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _waiting?.Unregister(null);
        _called.Dispose();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int process);
}

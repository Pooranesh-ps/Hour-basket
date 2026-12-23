using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HourBasket.Core;

namespace HourBasket.Tracking;

/// <summary>Reads the foreground app and idle time through the Win32 API.</summary>
public sealed unsafe class WindowsActivitySource : IActivitySource
{
    // Store apps can appear inside a window that belongs to this shared host process.
    private const string StoreAppHost = "ApplicationFrameHost";

    // Parts of Windows that come to the front for a moment but are not apps, and HourBasket itself.
    private static readonly HashSet<string> IgnoredProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "LockApp",
        "LogonUI",
        "SearchApp",
        "SearchHost",
        "ShellExperienceHost",
        "ShellHost",
        "StartMenuExperienceHost",
        "TextInputHost",
        "HourBasket",
        "HourBasket.Tracker",
    };

    // File Explorer is a real app, but its process also draws the desktop, taskbar and task switcher.
    private static readonly HashSet<string> ShellWindowClasses = new(StringComparer.Ordinal)
    {
        "ForegroundStaging",
        "MultitaskingViewFrame",
        "NotifyIconOverflowWindow",
        "Progman",
        "Shell_SecondaryTrayWnd",
        "Shell_TrayWnd",
        "TaskListThumbnailWnd",
        "TopLevelWindowForOverflowXamlIsland",
        "WorkerW",
        "XamlExplorerHostIslandWindow",
    };

    private (nint Window, uint ProcessId, AppIdentity App)? _last;

    public AppIdentity? GetForegroundApp()
    {
        var window = NativeMethods.GetForegroundWindow();
        if (window == 0)
        {
            return null;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
        {
            return null;
        }

        // The same window is usually in front for many samples, so skip the process lookup.
        if (_last is { } last && last.Window == window && last.ProcessId == processId)
        {
            return last.App;
        }

        var app = ProcessResolver.Resolve(processId);
        if (app is not null && IsNamed(app, StoreAppHost))
        {
            var hosted = FindHostedProcess(window, processId);
            app = hosted == 0 ? null : ProcessResolver.Resolve(hosted);
        }

        if (app is null
            || IgnoredProcesses.Contains(app.ProcessName)
            || (IsNamed(app, "explorer") && ShellWindowClasses.Contains(GetClassName(window))))
        {
            return null;
        }

        _last = (window, processId, app);
        return app;
    }

    public ForegroundWindow GetForegroundWindow()
    {
        const uint RootOwner = 3;
        var window = NativeMethods.GetForegroundWindow();
        var owner = NativeMethods.GetAncestor(window, RootOwner);
        return new ForegroundWindow(window, owner == 0 ? window : owner);
    }

    public TimeSpan GetTimeSinceLastInput()
    {
        var info = new NativeMethods.LastInputInfo { Size = (uint)sizeof(NativeMethods.LastInputInfo) };
        if (!NativeMethods.GetLastInputInfo(ref info))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        // Both values are 32-bit tick counts that wrap every 49.7 days. Unsigned subtraction handles that.
        var elapsed = unchecked((uint)Environment.TickCount - info.Time);
        return TimeSpan.FromMilliseconds(elapsed);
    }

    /// <summary>
    /// Video players and browsers ask Windows to keep the display on while a video plays. There is
    /// no way to see which app asked, only that one did.
    /// </summary>
    public bool IsVideoPlaying()
    {
        const int SystemExecutionState = 16;
        const uint DisplayRequired = 2;

        uint state;
        return NativeMethods.CallNtPowerInformation(SystemExecutionState, null, 0, &state, sizeof(uint)) == 0
            && (state & DisplayRequired) != 0;
    }

    private static string GetClassName(nint window)
    {
        const int MaxLength = 256;
        var name = stackalloc char[MaxLength];
        return new string(name, 0, NativeMethods.GetClassNameW(window, name, MaxLength));
    }

    private static bool IsNamed(AppIdentity app, string processName) =>
        string.Equals(app.ProcessName, processName, StringComparison.OrdinalIgnoreCase);

    private static uint FindHostedProcess(nint window, uint hostProcessId)
    {
        var search = new HostedProcessSearch { HostProcessId = hostProcessId };
        NativeMethods.EnumChildWindows(window, &CheckChildWindow, (nint)(&search));
        return search.FoundProcessId;
    }

    [UnmanagedCallersOnly]
    private static int CheckChildWindow(nint window, nint parameter)
    {
        ref var search = ref Unsafe.AsRef<HostedProcessSearch>((void*)parameter);
        _ = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0 || processId == search.HostProcessId)
        {
            return 1; // Keep looking.
        }

        search.FoundProcessId = processId;
        return 0;
    }

    private struct HostedProcessSearch
    {
        public uint HostProcessId;
        public uint FoundProcessId;
    }
}

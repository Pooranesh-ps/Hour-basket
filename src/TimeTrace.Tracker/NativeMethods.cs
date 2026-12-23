using System.Runtime.InteropServices;

namespace TimeTrace.Tracker;

internal static unsafe partial class NativeMethods
{
    public const uint WmDestroy = 0x0002;
    public const uint WmEndSession = 0x0016;
    public const uint WmContextMenu = 0x007B;
    public const uint WmNull = 0x0000;
    public const uint WmTimer = 0x0113;
    public const uint WmLeftButtonUp = 0x0202;
    public const uint WmRightButtonUp = 0x0205;
    public const uint WmPowerBroadcast = 0x0218;
    public const uint WmSessionChange = 0x02B1;
    public const uint WmApp = 0x8000;

    public const nuint PowerSuspend = 0x4;
    public const nuint PowerResumeAutomatic = 0x12;

    public const nuint SessionConsoleConnect = 0x1;
    public const nuint SessionConsoleDisconnect = 0x2;
    public const nuint SessionRemoteConnect = 0x3;
    public const nuint SessionRemoteDisconnect = 0x4;
    public const nuint SessionLock = 0x7;
    public const nuint SessionUnlock = 0x8;

    public const uint EventSystemForeground = 0x0003;
    public const uint WinEventOutOfContext = 0x0000;

    public const uint NotifyAdd = 0;
    public const uint NotifyModify = 1;
    public const uint NotifyDelete = 2;
    public const uint NotifyFlagMessage = 0x1;
    public const uint NotifyFlagIcon = 0x2;
    public const uint NotifyFlagTip = 0x4;
    public const uint NotifyFlagInfo = 0x10;
    public const uint InfoUserIcon = 0x4;
    public const uint InfoNoSound = 0x10;
    public const uint InfoRespectQuietTime = 0x80;
    public const uint BalloonClicked = 0x0405;

    // States in which a notification would cover a game, a video or a presentation.
    public const int UserBusy = 2;
    public const int UserPresenting = 4;

    public const uint MenuString = 0x0000;
    public const uint MenuGrayed = 0x0001;
    public const uint MenuSeparator = 0x0800;
    public const uint TrackReturnCommand = 0x0100;
    public const uint TrackRightButton = 0x0002;

    public const int ProcessPowerThrottling = 4;
    public const uint PowerThrottlingExecutionSpeed = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetProcessInformation(
        nint process, int informationClass, PowerThrottlingState* information, uint size);

    [LibraryImport("kernel32.dll")]
    public static partial nint GetCurrentProcess();

    [StructLayout(LayoutKind.Sequential)]
    public struct TcpRow
    {
        public uint State;
        public uint LocalAddress;
        public uint LocalPort;
        public uint RemoteAddress;
        public uint RemotePort;
        public uint ProcessId;
    }

    [LibraryImport("iphlpapi.dll")]
    public static partial uint GetExtendedTcpTable(
        byte* table, ref uint size, [MarshalAs(UnmanagedType.Bool)] bool isSorted, uint family, int kind, uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    public struct WindowClass
    {
        public uint Style;
        public delegate* unmanaged<nint, uint, nuint, nint, nint> Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public char* MenuName;
        public char* ClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Message
    {
        public nint Window;
        public uint Id;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public Point Point;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public nint Icon;
        public fixed char Tip[128];
        public uint State;
        public uint StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint GetModuleHandleW(string? name);

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial ushort RegisterClassW(WindowClass* windowClass);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateWindowExW(
        uint extendedStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial nint DefWindowProcW(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial int GetMessageW(Message* message, nint window, uint min, uint max);

    [LibraryImport("user32.dll")]
    public static partial nint DispatchMessageW(Message* message);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessageW(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    public static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint RegisterWindowMessageW(string name);

    /// <summary>Lets Windows delay the timer a little, so it can wake the processor less often.</summary>
    [LibraryImport("user32.dll")]
    public static partial nuint SetCoalescableTimer(
        nint window, nuint id, uint milliseconds, nint callback, uint toleranceMilliseconds);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool KillTimer(nint window, nuint id);

    [LibraryImport("user32.dll")]
    public static partial nint SetWinEventHook(
        uint firstEvent, uint lastEvent, nint module,
        delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void> callback,
        uint processId, uint threadId, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWinEvent(nint hook);

    [LibraryImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSRegisterSessionNotification(nint window, uint flags);

    [LibraryImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Shell_NotifyIconW(uint action, NotifyIconData* data);

    [LibraryImport("shell32.dll")]
    public static partial int SHQueryUserNotificationState(out int state);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint ExtractIconExW(string path, int index, nint* large, nint* small, uint count);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(nint icon);

    [LibraryImport("user32.dll")]
    public static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AppendMenuW(nint menu, uint flags, nuint id, string? text);

    [LibraryImport("user32.dll")]
    public static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out Point point);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetNamedPipeClientProcessId(nint pipe, out uint processId);

    // Not after a crash, a hang or a restart of Windows.
    public const int RestartAfterUpdateOnly = 1 | 2 | 8;

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int RegisterApplicationRestart(string? arguments, int flags);
}

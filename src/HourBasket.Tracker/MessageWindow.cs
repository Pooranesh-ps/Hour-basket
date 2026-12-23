using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HourBasket.Tracker;

/// <summary>
/// A hidden window that receives messages from Windows, and the loop that waits for them. All of
/// the tracker's work happens on this loop's thread.
/// </summary>
/// <remarks>
/// It is a normal window that is never shown, because message-only windows do not receive power
/// and shutdown messages.
/// </remarks>
internal sealed unsafe class MessageWindow : IDisposable
{
    private const string ClassName = "HourBasket.Tracker";
    private const uint WmRunPosted = NativeMethods.WmApp + 1;

    // Windows calls back into static functions, so they need a way to reach the one instance.
    private static MessageWindow? _instance;

    private readonly ConcurrentQueue<Action> _posted = new();
    private readonly nint _foregroundHook;

    public MessageWindow()
    {
        _instance = this;
        var module = NativeMethods.GetModuleHandleW(null);
        fixed (char* className = ClassName)
        {
            var windowClass = new NativeMethods.WindowClass
            {
                Procedure = &OnMessage,
                Instance = module,
                ClassName = className,
            };
            if (NativeMethods.RegisterClassW(&windowClass) == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }

        Handle = NativeMethods.CreateWindowExW(0, ClassName, "HourBasket", 0, 0, 0, 0, 0, 0, 0, module, 0);
        if (Handle == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        NativeMethods.WTSRegisterSessionNotification(Handle, 0);
        _foregroundHook = NativeMethods.SetWinEventHook(
            NativeMethods.EventSystemForeground,
            NativeMethods.EventSystemForeground,
            0,
            &OnForegroundEvent,
            0,
            0,
            NativeMethods.WinEventOutOfContext);
    }

    /// <summary>Raised when another window comes to the front.</summary>
    public event Action? ForegroundChanged;

    /// <summary>Raised for messages this class does not handle itself.</summary>
    public event Action<uint, nuint, nint>? MessageReceived;

    /// <summary>Raised when something posted to the loop fails.</summary>
    public event Action<Exception>? Failed;

    public nint Handle { get; }

    /// <summary>Runs an action on the loop's thread. It can be called from any thread.</summary>
    public void Post(Action action)
    {
        _posted.Enqueue(action);
        NativeMethods.PostMessageW(Handle, WmRunPosted, 0, 0);
    }

    /// <summary>Handles messages until <see cref="Quit"/> is called.</summary>
    public static void Run()
    {
        NativeMethods.Message message;
        while (NativeMethods.GetMessageW(&message, 0, 0, 0) > 0)
        {
            NativeMethods.DispatchMessageW(&message);
        }
    }

    public static void Quit() => NativeMethods.PostQuitMessage(0);

    public void Dispose()
    {
        NativeMethods.UnhookWinEvent(_foregroundHook);
        NativeMethods.DestroyWindow(Handle);
        _instance = null;
    }

    [UnmanagedCallersOnly]
    private static void OnForegroundEvent(
        nint hook, uint eventId, nint window, int objectId, int childId, uint thread, uint time) =>
        _instance?.Guard(() => _instance?.ForegroundChanged?.Invoke());

    [UnmanagedCallersOnly]
    private static nint OnMessage(nint window, uint message, nuint wParam, nint lParam)
    {
        if (_instance is { } instance)
        {
            if (message == WmRunPosted)
            {
                while (instance._posted.TryDequeue(out var action))
                {
                    instance.Guard(action);
                }

                return 0;
            }

            instance.Guard(() => instance.MessageReceived?.Invoke(message, wParam, lParam));
        }

        return NativeMethods.DefWindowProcW(window, message, wParam, lParam);
    }

    /// <summary>An exception must not travel through Windows code, because that ends the process.</summary>
    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            Failed?.Invoke(exception);
        }
    }
}

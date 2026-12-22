namespace TimeTrace.Tracker;

/// <summary>The icon next to the clock. It shows that TimeTrace is running and offers pause and quit.</summary>
internal sealed unsafe class TrayIcon : IDisposable
{
    public const uint CallbackMessage = NativeMethods.WmApp + 2;

    private const uint IconId = 1;
    private const int CommandOpen = 1;
    private const int CommandPause = 2;
    private const int CommandQuit = 3;

    private readonly nint _window;
    private readonly nint _icon;
    private string _tip = "TimeTrace";

    public TrayIcon(nint window)
    {
        _window = window;
        nint icon;
        if (NativeMethods.ExtractIconExW(Environment.ProcessPath!, 0, null, &icon, 1) > 0)
        {
            _icon = icon;
        }

        Add();
    }

    public event Action? OpenRequested;

    public event Action? PauseToggled;

    public event Action? QuitRequested;

    /// <summary>Shows the icon. It has to be shown again when the taskbar restarts.</summary>
    public void Add() => Notify(NativeMethods.NotifyAdd);

    public void SetTip(string tip)
    {
        if (tip != _tip)
        {
            _tip = tip;
            Notify(NativeMethods.NotifyModify);
        }
    }

    public void OnCallback(nint lParam, bool isPaused)
    {
        switch ((uint)lParam & 0xFFFF)
        {
            case NativeMethods.WmLeftButtonDoubleClick:
                OpenRequested?.Invoke();
                break;
            case NativeMethods.WmRightButtonUp or NativeMethods.WmContextMenu:
                ShowMenu(isPaused);
                break;
        }
    }

    public void Dispose()
    {
        Notify(NativeMethods.NotifyDelete);
        if (_icon != 0)
        {
            NativeMethods.DestroyIcon(_icon);
        }
    }

    private void ShowMenu(bool isPaused)
    {
        var menu = NativeMethods.CreatePopupMenu();
        NativeMethods.AppendMenuW(
            menu, NativeMethods.MenuString | NativeMethods.MenuGrayed, 0, isPaused ? "Tracking is paused" : "Tracking");
        NativeMethods.AppendMenuW(menu, NativeMethods.MenuSeparator, 0, null);
        NativeMethods.AppendMenuW(menu, NativeMethods.MenuString, CommandOpen, "Open TimeTrace");
        NativeMethods.AppendMenuW(
            menu, NativeMethods.MenuString, CommandPause, isPaused ? "Resume tracking" : "Pause tracking");
        NativeMethods.AppendMenuW(menu, NativeMethods.MenuSeparator, 0, null);
        NativeMethods.AppendMenuW(menu, NativeMethods.MenuString, CommandQuit, "Quit and stop tracking");

        // Without the foreground call the menu would stay open after a click elsewhere.
        NativeMethods.GetCursorPos(out var point);
        NativeMethods.SetForegroundWindow(_window);
        var command = NativeMethods.TrackPopupMenuEx(
            menu, NativeMethods.TrackReturnCommand | NativeMethods.TrackRightButton, point.X, point.Y, _window, 0);
        NativeMethods.PostMessageW(_window, NativeMethods.WmNull, 0, 0);
        NativeMethods.DestroyMenu(menu);

        switch (command)
        {
            case CommandOpen:
                OpenRequested?.Invoke();
                break;
            case CommandPause:
                PauseToggled?.Invoke();
                break;
            case CommandQuit:
                QuitRequested?.Invoke();
                break;
        }
    }

    private void Notify(uint action)
    {
        var data = new NativeMethods.NotifyIconData
        {
            Size = (uint)sizeof(NativeMethods.NotifyIconData),
            Window = _window,
            Id = IconId,
            Flags = NativeMethods.NotifyFlagMessage | NativeMethods.NotifyFlagIcon | NativeMethods.NotifyFlagTip,
            CallbackMessage = CallbackMessage,
            Icon = _icon,
        };

        // The buffer holds 128 characters including the zero at the end.
        _tip.AsSpan(0, Math.Min(_tip.Length, 127)).CopyTo(new Span<char>(data.Tip, 128));
        NativeMethods.Shell_NotifyIconW(action, &data);
    }
}

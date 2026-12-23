using HourBasket.App.Pages;
using HourBasket.App.Services;
using HourBasket.Database;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using WinRT;
using Windows.Graphics;

namespace HourBasket.App;

public sealed partial class MainWindow : Window
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(15);

    private readonly AppSession _session = App.Current.Session;
    private readonly DispatcherTimer _refreshTimer = new() { Interval = RefreshInterval };
    private bool _isRefreshing;
    private bool _isClosed;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "HourBasket.ico"));

        SetSize();
        ApplyTheme();
        _session.StatusChanged += UpdateStatus;
        Closed += (_, _) =>
        {
            _isClosed = true;
            _refreshTimer.Stop();
            _session.StatusChanged -= UpdateStatus;
        };

        // Nothing is loaded while the window is hidden or minimised.
        _refreshTimer.Tick += async (_, _) => await RefreshAsync();
        VisibilityChanged += async (_, args) =>
        {
            if (args.Visible)
            {
                _refreshTimer.Start();
                await RefreshAsync();
            }
            else
            {
                _refreshTimer.Stop();
            }
        };

        Root.Loaded += async (_, _) =>
        {
            if (await Welcome.ShowOnceAsync(_session, Root))
            {
                OpenSettings();
            }
        };

        UpdateStatus();
        Navigation.SelectedItem = Navigation.MenuItems[0];
    }

    public void BringToFront()
    {
        if (GetPresenter() is { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    public void ApplyTheme()
    {
        Root.RequestedTheme = _session.Settings.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        AppWindow.TitleBar.PreferredTheme = _session.Settings.Theme switch
        {
            AppTheme.Light => TitleBarTheme.Light,
            AppTheme.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode,
        };
    }

    public void OpenSettings() => Navigation.SelectedItem = Navigation.SettingsItem;

    public void OpenHistory(HistoryTarget target) => ContentFrame.Navigate(typeof(HistoryPage), target);

    /// <summary>Loads the open page again, including the tracker's latest seconds.</summary>
    public async Task RefreshAsync()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            await _session.SaveTrackerAsync();
            if (!_isClosed && ContentFrame.Content is IRefreshable page)
            {
                await page.RefreshAsync();
            }
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void SetSize()
    {
        var scale = WindowScale.Get(this);
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var width = Math.Min((int)(1120 * scale), area.Width);
        var height = Math.Min((int)(780 * scale), area.Height);
        AppWindow.MoveAndResize(new RectInt32(
            area.X + ((area.Width - width) / 2), area.Y + ((area.Height - height) / 2), width, height));
        if (GetPresenter() is { } presenter)
        {
            presenter.PreferredMinimumWidth = (int)(640 * scale);
            presenter.PreferredMinimumHeight = (int)(480 * scale);
        }
    }

    // Compiled ahead of time, "is" does not recognise the real type of a Windows object. This asks the object.
    private OverlappedPresenter? GetPresenter() =>
        AppWindow.Presenter.Kind == AppWindowPresenterKind.Overlapped ? AppWindow.Presenter.As<OverlappedPresenter>() : null;

    private void UpdateStatus()
    {
        var before = StatusText.Text;
        (StatusText.Text, StatusButton.Content) = _session.Status switch
        {
            null => ("The tracker is not running.", "Start tracking"),
            { IsPaused: true } => ("Tracking is paused.", "Resume"),
            _ => ("Tracking in the background.", "Pause"),
        };
        if (before.Length > 0 && StatusText.Text != before)
        {
            StatusText.Announce();
        }
    }

    private async void OnStatusButtonClick(object sender, RoutedEventArgs args)
    {
        if (_session.Status is null)
        {
            await _session.StartTrackerAsync();
        }
        else
        {
            await _session.SaveSettingsAsync(settings => settings with { IsPaused = !settings.IsPaused });
        }

        await RefreshAsync();
    }

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var page = args.IsSettingsSelected
            ? typeof(SettingsPage)
            : args.SelectedItem?.As<NavigationViewItem>().Tag switch
            {
                "Dashboard" => typeof(DashboardPage),
                "Applications" => typeof(ApplicationsPage),
                "Websites" => typeof(WebsitesPage),
                "Timeline" => typeof(TimelinePage),
                "Reports" => typeof(ReportsPage),
                _ => null,
            };
        if (page is not null && ContentFrame.CurrentSourcePageType != page)
        {
            ContentFrame.Navigate(page);
            ContentFrame.BackStack.Clear();
            AppTitleBar.IsBackButtonVisible = false;
        }
    }

    private void OnNavigated(object sender, NavigationEventArgs args) =>
        AppTitleBar.IsBackButtonVisible = ContentFrame.CanGoBack;

    private void OnBackRequested(TitleBar sender, object args) => GoBack();

    private void OnBackInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        GoBack();
        args.Handled = true;
    }

    private void GoBack()
    {
        if (ContentFrame.CanGoBack)
        {
            ContentFrame.GoBack();
        }
    }

    private void OnPaneToggleRequested(TitleBar sender, object args) =>
        Navigation.IsPaneOpen = !Navigation.IsPaneOpen;
}

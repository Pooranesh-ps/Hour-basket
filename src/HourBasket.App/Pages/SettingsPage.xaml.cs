using System.Diagnostics;
using HourBasket.App.Services;
using HourBasket.Core;
using HourBasket.Database;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using WinRT;
using Windows.System;

namespace HourBasket.App.Pages;

public sealed partial class SettingsPage : Page, IRefreshable
{
    private static readonly TimeSpan[] IdleChoices =
    [
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(10),
        TimeSpan.FromMinutes(15),
    ];

    private static readonly TimeSpan[] LimitChoices =
    [
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30),
        TimeSpan.FromMinutes(45),
        TimeSpan.FromMinutes(60),
        TimeSpan.FromMinutes(90),
        TimeSpan.FromMinutes(120),
        TimeSpan.FromMinutes(180),
        TimeSpan.FromMinutes(240),
        TimeSpan.FromMinutes(360),
    ];

    private readonly AppSession _session = App.Current.Session;

    // Filling in the controls raises the same events as the user changing them.
    private bool _isLoading;
    private List<AppIdentity> _apps = [];
    private IReadOnlyList<Exclusion> _exclusions = [];
    private IReadOnlyList<LimitRow> _limits = [];
    private List<AppIdentity> _appsToLimit = [];

    public SettingsPage()
    {
        InitializeComponent();
        foreach (var choice in IdleChoices)
        {
            IdleThreshold.Items.Add(choice < TimeSpan.FromMinutes(1)
                ? $"{choice.TotalSeconds:0} seconds"
                : choice == TimeSpan.FromMinutes(1) ? "1 minute" : $"{choice.TotalMinutes:0} minutes");
        }

        foreach (var choice in LimitChoices)
        {
            LimitTime.Items.Add(Display.Duration(choice));
        }

        LimitTime.SelectedIndex = Array.IndexOf(LimitChoices, TimeSpan.FromHours(1));
        VersionText.Text = $"HourBasket {App.Version}";
    }

    private static string ExtensionsFolder => Path.Combine(AppContext.BaseDirectory, "extensions");

    public async Task RefreshAsync()
    {
        var (settings, apps, excludedApps, excludedDomains, limits) = await _session.QueryAsync((database, usage) => (
            database.LoadSettings(), database.GetKnownApps(), database.GetExcludedApps(), database.GetExcludedDomains(), usage.GetLimits()));

        var startsWithWindows = await StartupSetting.IsEnabledAsync();

        _isLoading = true;
        Tracking.IsOn = _session.Status is not null && !settings.IsPaused;
        TrackingText.Text = _session.Status switch
        {
            null => "The tracker is not running. Turn this on to start it.",
            { IsPaused: true } => "Paused. Nothing is recorded.",
            _ => "Runs in the background, even when this window is closed.",
        };
        Startup.IsOn = startsWithWindows;
        IdleThreshold.SelectedIndex = Array.IndexOf(IdleChoices, settings.IdleThreshold);
        Video.IsOn = settings.CountVideoAsActive;
        Theme.SelectedIndex = (int)settings.Theme;

        var exclusions = excludedDomains.Select(domain => new Exclusion(domain, new AppIdentity("", "", null), domain))
            .Concat(excludedApps.Select(app => new Exclusion(app.DisplayName, app, Domain: null)))
            .ToList();
        if (!exclusions.SequenceEqual(_exclusions))
        {
            Exclusions.ItemsSource = _exclusions = exclusions;
        }

        var choices = apps.Where(app => !excludedApps.Any(app.IsSameApp)).ToList();
        if (!choices.SequenceEqual(_apps))
        {
            _apps = choices;
            AppToExclude.ItemsSource = choices.Select(app => app.DisplayName).ToList();
        }

        if (!limits.SequenceEqual(_limits))
        {
            // Windows only understands lists of a type that this project creates itself.
            List<LimitRow> rows = [.. limits];
            Limits.ItemsSource = _limits = rows;
        }

        var appsToLimit = choices.Where(app => !limits.Any(limit => limit.Limit.ProcessName == app.ProcessName)).ToList();
        if (!appsToLimit.SequenceEqual(_appsToLimit))
        {
            _appsToLimit = appsToLimit;
            AppToLimit.ItemsSource = appsToLimit.Select(app => app.DisplayName).ToList();
        }

        _isLoading = false;

        var connected = _session.Status?.ConnectedBrowsers ?? [];
        var names = connected.Select(browser =>
            apps.FirstOrDefault(app => app.ProcessName.Equals(browser, StringComparison.OrdinalIgnoreCase))?.DisplayName
            ?? browser);
        ExtensionText.Text = connected.Count == 0
            ? "No browser is connected."
            : $"Connected to {string.Join(" and ", names)}.";
        ExtensionFolder.IsEnabled = Directory.Exists(ExtensionsFolder);

        var file = new FileInfo(_session.Paths.DatabasePath);
        DataText.Text = $"{file.FullName} ({(file.Exists ? file.Length / 1024.0 / 1024.0 : 0):0.0} MB)";
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await RefreshAsync();

    private async void OnTrackingToggled(object sender, RoutedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        var isOn = Tracking.IsOn;
        await _session.SaveSettingsAsync(settings => settings with { IsPaused = !isOn });
        if (isOn)
        {
            await _session.StartTrackerAsync();
        }

        await RefreshAsync();
    }

    private async void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (!_isLoading)
        {
            await StartupSetting.SetEnabledAsync(Startup.IsOn);
            await RefreshAsync();
        }
    }

    private async void OnIdleThresholdChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoading && IdleThreshold.SelectedIndex >= 0)
        {
            var threshold = IdleChoices[IdleThreshold.SelectedIndex];
            await _session.SaveSettingsAsync(settings => settings with { IdleThreshold = threshold });
        }
    }

    private async void OnVideoToggled(object sender, RoutedEventArgs e)
    {
        if (!_isLoading)
        {
            var isOn = Video.IsOn;
            await _session.SaveSettingsAsync(settings => settings with { CountVideoAsActive = isOn });
        }
    }

    private async void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoading && Theme.SelectedIndex >= 0)
        {
            var theme = (AppTheme)Theme.SelectedIndex;
            await _session.SaveSettingsAsync(settings => settings with { Theme = theme });
            App.Current.Window.ApplyTheme();
        }
    }

    private async void OnLimitDomainKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            await AddLimitDomainAsync();
        }
    }

    private async void OnAddLimitDomainClick(object sender, RoutedEventArgs e) => await AddLimitDomainAsync();

    private async Task AddLimitDomainAsync()
    {
        var domain = Domains.Normalize(LimitDomain.Text);
        LimitDomainError.Visibility = domain is null ? Visibility.Visible : Visibility.Collapsed;
        if (domain is null)
        {
            LimitDomainError.Announce();
        }
        else
        {
            var time = LimitChoices[LimitTime.SelectedIndex];
            await _session.ChangeRulesAsync(database => database.SetDomainDailyLimit(domain, time));
            LimitDomain.Text = "";
            await RefreshAsync();
        }
    }

    private async void OnAppToLimitChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoading && AppToLimit.SelectedIndex >= 0)
        {
            var app = _appsToLimit[AppToLimit.SelectedIndex];
            var time = LimitChoices[LimitTime.SelectedIndex];
            await _session.ChangeRulesAsync(database => database.SetAppDailyLimit(app.ProcessName, time));
            await RefreshAsync();
        }
    }

    private async void OnRemoveLimitClick(object sender, RoutedEventArgs e)
    {
        if (sender.As<FrameworkElement>().DataContext is LimitRow { Limit: var limit })
        {
            await _session.ChangeRulesAsync(database =>
            {
                if (limit.Domain is { } domain)
                {
                    database.SetDomainDailyLimit(domain, null);
                }
                else
                {
                    database.SetAppDailyLimit(limit.ProcessName!, null);
                }
            });
            await RefreshAsync();
        }
    }

    private async void OnDomainKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            await AddDomainAsync();
        }
    }

    private async void OnAddDomainClick(object sender, RoutedEventArgs e) => await AddDomainAsync();

    private async Task AddDomainAsync()
    {
        var domain = Domains.Normalize(DomainToExclude.Text);
        DomainError.Visibility = domain is null ? Visibility.Visible : Visibility.Collapsed;
        if (domain is null)
        {
            DomainError.Announce();
        }
        else
        {
            await _session.ChangeRulesAsync(database => database.SetDomainExcluded(domain, true));
            DomainToExclude.Text = "";
            await RefreshAsync();
        }
    }

    private async void OnAppToExcludeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoading && AppToExclude.SelectedIndex >= 0)
        {
            var app = _apps[AppToExclude.SelectedIndex];
            await _session.ChangeRulesAsync(database => database.SetAppExcluded(app.ProcessName, true));
            await RefreshAsync();
        }
    }

    private async void OnRemoveExclusionClick(object sender, RoutedEventArgs e)
    {
        if (sender.As<FrameworkElement>().DataContext is Exclusion exclusion)
        {
            await _session.ChangeRulesAsync(database =>
            {
                if (exclusion.Domain is { } domain)
                {
                    database.SetDomainExcluded(domain, false);
                }
                else
                {
                    database.SetAppExcluded(exclusion.App.ProcessName, false);
                }
            });
            await RefreshAsync();
        }
    }

    private void OnExtensionFolderClick(object sender, RoutedEventArgs e) => OpenFolder(ExtensionsFolder);

    private void OnOpenDataFolderClick(object sender, RoutedEventArgs e) => OpenFolder(_session.Paths.DataFolder);

    private static void OpenFolder(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        await _session.SaveTrackerAsync();
        var path = await FileExport.SaveCsvAsync($"HourBasket {DateTime.Now:yyyy-MM-dd}", async writer =>
        {
            var everything = new TimeRange(DateTimeOffset.UnixEpoch, DateTimeOffset.UtcNow.AddDays(1));
            var sessions = await _session.QueryAsync((database, _) => database.GetTimeline(everything));
            CsvExport.WriteSessions(writer, sessions, TimeZoneInfo.Local);
        });
        if (path is not null)
        {
            ShowDataResult($"Exported to {path}");
        }
    }

    private async void OnClearHistoryClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = "Clear all history?",
            Content = "This permanently deletes all recorded activity. Your settings, limits and exclusions are kept.",
            PrimaryButtonText = "Clear history",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await _session.ClearHistoryAsync();
            ShowDataResult("Your history was cleared.");
            await RefreshAsync();
        }
    }

    private void ShowDataResult(string text)
    {
        DataResult.Text = text;
        DataResult.Visibility = Visibility.Visible;
        DataResult.Announce();
    }
}

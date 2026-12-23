using HourBasket.App.Services;
using HourBasket.Core;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HourBasket.App.Pages;

/// <summary>What the history page shows: an app, or a website when there is a domain.</summary>
public sealed record HistoryTarget(AppIdentity App, string? Domain);

public sealed partial class HistoryPage : Page, IRefreshable
{
    private HistoryTarget? _target;
    private bool _isLoading;

    public HistoryPage() => InitializeComponent();

    public async Task RefreshAsync()
    {
        if (_target is not { } target)
        {
            return;
        }

        var (history, isTracked) = await App.Current.Session.QueryAsync((database, usage) => target.Domain is { } domain
            ? (usage.GetWebsiteHistory(domain), !database.GetExcludedDomains().Contains(domain))
            : (usage.GetAppHistory(target.App.ProcessName), !database.GetExcludedApps().Any(target.App.IsSameApp)));

        SummaryText.Text = history.DaysUsed == 0
            ? "Not used in the last 30 days."
            : $"{Display.Duration(history.Total)} on {history.DaysUsed} of the last 30 days. "
                + $"That is {Display.Duration(history.DailyAverage)} a day on average.";
        Chart.Show(history.Days, history.DaysUsed == 0 ? null : history.DailyAverage);
        _isLoading = true;
        Track.IsOn = isTracked;
        _isLoading = false;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        var target = _target = (HistoryTarget)e.Parameter;
        var name = target.Domain ?? target.App.DisplayName;
        TitleText.Text = name;
        Icon.Domain = target.Domain;
        Icon.Path = target.App.ExecutablePath;
        TrackTitle.Text = target.Domain is null ? "Track this app" : "Track this website";
        TrackHelp.Text = target.Domain is null
            ? "When this is off, time in this app is not recorded at all. Past usage is kept."
            : "When this is off, time here counts only as browser time. This includes subdomains. Past usage is kept.";
        AutomationProperties.SetName(Track, TrackTitle.Text);
        await RefreshAsync();
    }

    private async void OnTrackToggled(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _target is not { } target)
        {
            return;
        }

        var isExcluded = !Track.IsOn;
        await App.Current.Session.ChangeRulesAsync(database =>
        {
            if (target.Domain is { } domain)
            {
                database.SetDomainExcluded(domain, isExcluded);
            }
            else
            {
                database.SetAppExcluded(target.App.ProcessName, isExcluded);
            }
        });
    }
}

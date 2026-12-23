using HourBasket.App.Services;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HourBasket.App.Pages;

public sealed partial class DashboardPage : Page, IRefreshable
{
    public DashboardPage() => InitializeComponent();

    public async Task RefreshAsync()
    {
        var data = await App.Current.Session.QueryAsync(usage => usage.GetDashboard());

        TotalText.Text = Display.Duration(data.Today);
        ComparisonText.Text = data.Today == TimeSpan.Zero
            ? "Nothing recorded yet today. Your time appears here as you use your computer."
            : data.Comparison;

        TopAppIcon.Path = data.TopApp?.App.ExecutablePath;
        TopAppText.Text = data.TopApp?.App.DisplayName ?? "None yet";
        TopAppTime.Text = data.TopApp is { } app ? Display.Duration(app.Duration) : "";
        TopWebsiteIcon.Domain = data.TopWebsite?.Domain;
        TopWebsiteText.Text = data.TopWebsite?.Domain ?? "None yet";
        TopWebsiteTime.Text = data.TopWebsite is { } website ? Display.Duration(website.Duration) : "";

        Chart.Bars = data.Hours;
        Apps.Show(data.Apps);
        Websites.Show(data.Websites);
        Recent.Show(data.Recent);
        RecentPanel.Visibility = data.Recent.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await RefreshAsync();
}

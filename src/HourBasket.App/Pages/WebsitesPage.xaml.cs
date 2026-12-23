using System.Collections.ObjectModel;
using HourBasket.App.Services;
using HourBasket.Core;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HourBasket.App.Pages;

public sealed partial class WebsitesPage : Page, IRefreshable
{
    private const string AllBrowsers = "All browsers";

    private readonly ObservableCollection<WebsiteRow> _rows = [];
    private IReadOnlyList<AppIdentity> _browsers = [];
    private bool _isUpdatingBrowsers;

    public WebsitesPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        List.ItemsSource = _rows;
        BrowserFilter.Items.Add(AllBrowsers);
        BrowserFilter.SelectedIndex = 0;
    }

    public async Task RefreshAsync()
    {
        var sort = (UsageSort)Sort.SelectedIndex;
        var search = Search.Text;
        var browser = BrowserFilter.SelectedIndex > 0 ? _browsers[BrowserFilter.SelectedIndex - 1].ProcessName : null;
        var (rows, browsers) = await App.Current.Session.QueryAsync(
            usage => (usage.GetWebsites(sort, search, browser), usage.GetBrowsers()));

        // The search may have changed while this was loading. That change loads the list itself.
        if (search != Search.Text)
        {
            return;
        }

        _rows.UpdateTo(rows);
        ShowBrowsers(browsers, browser);
        Empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = browsers.Count == 0
            ? "No websites recorded yet. Add the browser extension to see which websites you use."
            : "No websites match.";
        SetUp.Visibility = browsers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await RefreshAsync();

    private void ShowBrowsers(IReadOnlyList<AppIdentity> browsers, string? selected)
    {
        if (browsers.SequenceEqual(_browsers))
        {
            return;
        }

        _isUpdatingBrowsers = true;
        _browsers = browsers;
        BrowserFilter.Items.Clear();
        BrowserFilter.Items.Add(AllBrowsers);
        var index = 0;
        foreach (var browser in browsers)
        {
            BrowserFilter.Items.Add(browser.DisplayName);
            if (browser.ProcessName == selected)
            {
                index = BrowserFilter.Items.Count - 1;
            }
        }

        BrowserFilter.SelectedIndex = index;
        _isUpdatingBrowsers = false;
    }

    private async void OnSearchChanged(object sender, TextChangedEventArgs e) => await RefreshAsync();

    private async void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_isUpdatingBrowsers)
        {
            await RefreshAsync();
        }
    }

    private void OnSetUpClick(object sender, RoutedEventArgs e) => App.Current.Window.OpenSettings();

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        var row = (WebsiteRow)e.ClickedItem;
        App.Current.Window.OpenHistory(new HistoryTarget(row.Browser, row.Domain));
    }
}

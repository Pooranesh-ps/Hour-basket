using System.Collections.ObjectModel;
using HourBasket.App.Services;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HourBasket.App.Pages;

public sealed partial class ApplicationsPage : Page, IRefreshable
{
    private readonly ObservableCollection<AppRow> _rows = [];

    public ApplicationsPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        List.ItemsSource = _rows;
    }

    public async Task RefreshAsync()
    {
        var sort = (UsageSort)Sort.SelectedIndex;
        var rows = await App.Current.Session.QueryAsync(usage => usage.GetApps(sort));
        _rows.UpdateTo(rows);
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await RefreshAsync();

    private async void OnSortChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await RefreshAsync();
        }
    }

    private void OnItemClick(object sender, ItemClickEventArgs e) =>
        App.Current.Window.OpenHistory(new HistoryTarget(((AppRow)e.ClickedItem).App, Domain: null));
}

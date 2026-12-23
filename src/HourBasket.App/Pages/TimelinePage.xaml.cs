using HourBasket.App.Services;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HourBasket.App.Pages;

public sealed partial class TimelinePage : Page, IRefreshable
{
    private DateOnly _day = Today;

    public TimelinePage()
    {
        InitializeComponent();
        Day.MaxDate = ToPickerDate(_day);
        Day.Date = ToPickerDate(_day);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public async Task RefreshAsync()
    {
        var day = _day;
        var includeShort = ShowShort.IsChecked == true;
        var (rows, total) = await App.Current.Session.QueryAsync((database, usage) => (
            usage.GetTimeline(day, includeShort),
            database.GetTotals(usage.GetPeriod(PeriodKind.Day, day).ToRange(usage.Zone)).Active));

        List.Show(rows);
        Panel.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        SummaryText.Text = total == TimeSpan.Zero
            ? "Nothing recorded on this day."
            : $"{Display.Duration(total)} of active time. Websites are shown inside their browser's time.";
        Next.IsEnabled = day < Today;
        Day.MaxDate = ToPickerDate(Today);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await RefreshAsync();

    // Noon keeps the date the same whatever the time zone does.
    private static DateTimeOffset ToPickerDate(DateOnly day) => new(day.ToDateTime(new TimeOnly(12, 0)));

    private void OnPreviousClick(object sender, RoutedEventArgs e) => Day.Date = ToPickerDate(_day.AddDays(-1));

    private void OnNextClick(object sender, RoutedEventArgs e) => Day.Date = ToPickerDate(_day.AddDays(1));

    private async void OnShowShortClick(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void OnDateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (args.NewDate is not { } date)
        {
            // Clicking the selected day clears it. Keep showing that day.
            sender.Date = ToPickerDate(_day);
            return;
        }

        var day = DateOnly.FromDateTime(date.LocalDateTime);
        if (day != _day)
        {
            _day = day;
            await RefreshAsync();
        }
    }
}

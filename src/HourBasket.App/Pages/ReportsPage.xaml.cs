using HourBasket.App.Services;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HourBasket.App.Pages;

public sealed partial class ReportsPage : Page, IRefreshable
{
    private DateOnly _day = Today;
    private PeriodKind _kind = PeriodKind.Week;
    private ReportData? _report;

    public ReportsPage() => InitializeComponent();

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public async Task RefreshAsync()
    {
        var (day, kind) = (_day, _kind);
        var report = await App.Current.Session.QueryAsync(usage => usage.GetReport(usage.GetPeriod(kind, day)));
        if ((day, kind) != (_day, _kind))
        {
            return;
        }

        _report = report;
        PeriodText.Text = report.Period.Title(Today);
        Next.IsEnabled = report.Period.LastDay < Today;
        ActiveText.Text = Display.Duration(report.Totals.Active);
        ComparisonText.Text = report.Comparison;
        AverageText.Text = Display.Duration(report.DailyAverage);
        Average.Visibility = kind == PeriodKind.Day ? Visibility.Collapsed : Visibility.Visible;
        IdleText.Text = Display.Duration(report.Totals.Idle);
        Chart.Show(report.Bars, kind == PeriodKind.Day || report.Totals.Active == TimeSpan.Zero ? null : report.DailyAverage);
        Apps.Show(report.Apps);
        Websites.Show(report.Websites);
        UnknownText.Text = report.UnknownWebsite < TimeSpan.FromMinutes(1)
            ? "Part of browser time."
            : $"Part of browser time. Another {Display.Duration(report.UnknownWebsite)} had no known website.";
        UnknownText.Visibility = report.Websites.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await RefreshAsync();

    private async void OnKindChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var kind = (PeriodKind)sender.Items.IndexOf(sender.SelectedItem);
        if (IsLoaded && kind != _kind)
        {
            _kind = kind;
            await RefreshAsync();
        }
    }

    private async void OnPreviousClick(object sender, RoutedEventArgs e) => await MoveAsync(period => period.Previous());

    private async void OnNextClick(object sender, RoutedEventArgs e) => await MoveAsync(period => period.Next());

    private async Task MoveAsync(Func<Period, Period> move)
    {
        if (_report is null)
        {
            return;
        }

        var period = move(_report.Period);
        _day = period.Contains(Today) ? Today : period.FirstDay;
        await RefreshAsync();
    }

    private async void OnExportReportClick(object sender, RoutedEventArgs e)
    {
        if (_report is { } report)
        {
            await FileExport.SaveCsvAsync($"HourBasket report {report.Period.FirstDay:yyyy-MM-dd}", writer =>
            {
                CsvExport.WriteReport(writer, report);
                return Task.CompletedTask;
            });
        }
    }

    private async void OnExportSessionsClick(object sender, RoutedEventArgs e)
    {
        if (_report?.Period is { } period)
        {
            await FileExport.SaveCsvAsync($"HourBasket sessions {period.FirstDay:yyyy-MM-dd}", async writer =>
            {
                var sessions = await App.Current.Session.QueryAsync(
                    (database, usage) => database.GetTimeline(period.ToRange(usage.Zone)));
                CsvExport.WriteSessions(writer, sessions, TimeZoneInfo.Local);
            });
        }
    }
}

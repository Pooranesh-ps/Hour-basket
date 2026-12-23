using System.Globalization;
using HourBasket.Core;
using HourBasket.Database;
using HourBasket.Presentation;

namespace HourBasket.UnitTests;

public sealed class UsageServiceTests : IDisposable
{
    private static readonly TimeZoneInfo Kolkata = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
    private static readonly AppIdentity Brave = new("brave", "Brave Browser", null);
    private static readonly AppIdentity Chrome = new("chrome", "Google Chrome", null);
    private static readonly AppIdentity Code = new("Code", "Visual Studio Code", null);

    private readonly string _folder = Directory.CreateTempSubdirectory("hourbasket-tests-").FullName;
    private readonly UsageDatabase _database;
    private readonly UsageService _service;

    public UsageServiceTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        _database = new UsageDatabase(Path.Combine(_folder, "test.db"));

        // Wednesday 23 December 2026, 15:00 in Kolkata.
        var clock = new FakeClock { Now = At("2026-12-23 15:00") };
        _service = new UsageService(_database, clock, Kolkata, DayOfWeek.Monday);
    }

    public void Dispose()
    {
        _database.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void The_dashboard_is_empty_without_data()
    {
        var dashboard = _service.GetDashboard();

        Assert.Equal(TimeSpan.Zero, dashboard.Today);
        Assert.Null(dashboard.TopApp);
        Assert.Null(dashboard.TopWebsite);
        Assert.Empty(dashboard.Recent);
        Assert.Equal(24, dashboard.Hours.Count);
    }

    [Fact]
    public void The_dashboard_adds_up_today_in_local_time()
    {
        Add(Code, "2026-12-22 23:30", "2026-12-23 00:30");
        Add(Brave, "2026-12-23 09:45", "2026-12-23 11:00", ("youtube.com", 50), ("github.com", 20));
        Add(Chrome, "2026-12-23 11:00", "2026-12-23 11:40", ("github.com", 35));

        var dashboard = _service.GetDashboard();

        Assert.Equal(TimeSpan.FromMinutes(30 + 75 + 40), dashboard.Today);
        Assert.Equal(Brave, dashboard.TopApp?.App);

        // GitHub is used in two browsers, which together beat YouTube.
        Assert.Equal(("github.com", 55.0), (dashboard.TopWebsite?.Domain, dashboard.TopWebsite?.Duration.TotalMinutes));
        Assert.Equal(30, dashboard.Hours[0].Value.TotalMinutes);
        Assert.Equal(15, dashboard.Hours[9].Value.TotalMinutes);
        Assert.Equal(60, dashboard.Hours[10].Value.TotalMinutes);
        Assert.Equal(dashboard.Today, dashboard.Hours.Aggregate(TimeSpan.Zero, (sum, hour) => sum + hour.Value));
    }

    [Fact]
    public void Yesterday_is_compared_up_to_the_same_time()
    {
        Add(Code, "2026-12-22 14:00", "2026-12-22 20:00");
        Add(Code, "2026-12-23 09:00", "2026-12-23 11:00");

        Assert.Equal("1h 00m more than yesterday by this time", _service.GetDashboard().Comparison);
    }

    [Fact]
    public void Apps_show_day_week_and_month()
    {
        Add(Code, "2026-12-02 10:00", "2026-12-02 11:00");
        Add(Code, "2026-12-21 10:00", "2026-12-21 11:00");
        Add(Brave, "2026-12-22 10:00", "2026-12-22 13:00");
        Add(Code, "2026-12-23 10:00", "2026-12-23 11:00");

        var apps = _service.GetApps(UsageSort.MostUsed);

        Assert.Equal([Code, Brave], apps.Select(row => row.App));
        Assert.Equal((1.0, 2.0, 3.0), (apps[0].Today.TotalHours, apps[0].Week.TotalHours, apps[0].Month.TotalHours));
        Assert.Equal(0.4, apps[0].ShareOfWeek, precision: 6);
        Assert.Equal([Brave, Code], _service.GetApps(UsageSort.Name).Select(row => row.App));
        Assert.Equal([Brave, Code], _service.GetApps(UsageSort.LeastUsed).Select(row => row.App));
    }

    [Fact]
    public void Websites_can_be_searched_and_filtered_by_browser()
    {
        Add(Brave, "2026-12-23 09:00", "2026-12-23 10:00", ("youtube.com", 30), ("github.com", 30));
        Add(Chrome, "2026-12-23 10:00", "2026-12-23 11:00", ("github.com", 60));

        Assert.Equal(3, _service.GetWebsites(UsageSort.MostUsed, "", null).Count);
        Assert.Equal(2, _service.GetWebsites(UsageSort.MostUsed, "GIT", null).Count);
        Assert.Equal(
            ("github.com", Chrome),
            Assert.Single(_service.GetWebsites(UsageSort.MostUsed, "", "chrome")) is var row
                ? (row.Domain, row.Browser)
                : default);
    }

    [Fact]
    public void A_week_report_adds_up()
    {
        Add(Code, "2026-12-14 10:00", "2026-12-14 15:00");
        Add(Code, "2026-12-21 10:00", "2026-12-21 12:00");
        Add(Brave, "2026-12-23 10:00", "2026-12-23 12:00", ("github.com", 90));

        var report = _service.GetReport(_service.GetPeriod(PeriodKind.Week, _service.Today));

        Assert.Equal(new DateOnly(2026, 12, 21), report.Period.FirstDay);
        Assert.Equal(4, report.Totals.Active.TotalHours);
        Assert.Equal(1.5, report.Totals.Websites.TotalHours);
        Assert.Equal(30, report.UnknownWebsite.TotalMinutes);
        Assert.Equal([2, 0, 2, 0, 0, 0, 0], report.Bars.Select(bar => bar.Value.TotalHours));
        Assert.Equal(1.0, report.Apps.Sum(row => row.Share), precision: 6);
        Assert.Equal("1h 00m less than the week before by this point", report.Comparison);
        Assert.Equal(80, report.DailyAverage.TotalMinutes);
    }

    [Fact]
    public void Periods_step_through_the_calendar()
    {
        var month = Period.Containing(PeriodKind.Month, new DateOnly(2027, 1, 31), DayOfWeek.Monday);
        Assert.Equal(new DateOnly(2027, 2, 28), month.Next().LastDay);
        Assert.Equal(new DateOnly(2026, 12, 1), month.Previous().FirstDay);

        var week = Period.Containing(PeriodKind.Week, new DateOnly(2026, 12, 27), DayOfWeek.Monday);
        Assert.Equal((new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27)), (week.FirstDay, week.LastDay));
    }

    [Fact]
    public void The_timeline_joins_repeated_use_and_hides_short_sessions()
    {
        Add(Brave, "2026-12-23 09:00:00", "2026-12-23 09:20:00", ("github.com", 15));
        Add(Code, "2026-12-23 09:20:00", "2026-12-23 09:20:10");
        Add(Brave, "2026-12-23 09:20:10", "2026-12-23 09:30:10", ("github.com", 5));
        Add(Brave, "2026-12-23 11:00:00", "2026-12-23 11:10:00");

        var rows = _service.GetTimeline(_service.Today, includeShort: false);

        Assert.Equal([30.0, 10.0], rows.Select(row => row.Active.TotalMinutes));
        Assert.Equal(new DateTime(2026, 12, 23, 9, 0, 0), rows[0].Start);
        Assert.Equal(20, Assert.Single(rows[0].Websites).Duration.TotalMinutes);
        Assert.Equal(4, _service.GetTimeline(_service.Today, includeShort: true).Count);
    }

    [Fact]
    public void Exported_sessions_mark_websites_as_part_of_their_browser()
    {
        Add(Brave, "2026-12-23 09:00", "2026-12-23 10:00", ("github.com", 30));
        using var writer = new StringWriter();

        CsvExport.WriteSessions(writer, _service.GetSessions(_service.Today), Kolkata);

        Assert.Equal(
            """
            Type,Application,Website,Start,End,Seconds
            Application,Brave Browser,,2026-12-23 09:00:00+05:30,2026-12-23 10:00:00+05:30,3600
            Website,Brave Browser,github.com,2026-12-23 09:00:00+05:30,2026-12-23 09:30:00+05:30,1800

            """.ReplaceLineEndings("\r\n"),
            writer.ToString());
    }

    [Fact]
    public void Exported_names_cannot_break_out_of_their_cell()
    {
        Add(new AppIdentity("odd", "=cmd(\"x\"), Inc", null), "2026-12-23 09:00", "2026-12-23 10:00");
        using var writer = new StringWriter();

        CsvExport.WriteReport(writer, _service.GetReport(_service.GetPeriod(PeriodKind.Day, _service.Today)));

        Assert.Contains("Application,\"'=cmd(\"\"x\"\"), Inc\",3600,1.0000", writer.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, "0s")]
    [InlineData(59.9, "59s")]
    [InlineData(60, "1m")]
    [InlineData(3599, "59m")]
    [InlineData(31_200, "8h 40m")]
    [InlineData(360_000, "100h 00m")]
    public void Durations_are_short(double seconds, string expected) =>
        Assert.Equal(expected, Display.Duration(TimeSpan.FromSeconds(seconds)));

    private static DateTimeOffset At(string local) =>
        new(DateTime.Parse(local, CultureInfo.InvariantCulture), TimeSpan.FromHours(5.5));

    private void Add(AppIdentity app, string start, string end, params (string Domain, int Minutes)[] websites)
    {
        var session = new UsageSession(Guid.NewGuid(), app, At(start), At(end));
        var visits = new List<WebsiteSession>();
        var time = session.Start;
        foreach (var (domain, minutes) in websites)
        {
            visits.Add(new WebsiteSession(Guid.NewGuid(), session.Id, domain, time, time.AddMinutes(minutes)));
            time = time.AddMinutes(minutes);
        }

        _database.Save(new SessionBatch([session], visits, []));
    }
}

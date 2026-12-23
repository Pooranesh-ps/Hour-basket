// Fills a database with a year of made-up, busy days and measures every page's queries.
using System.Diagnostics;
using System.Globalization;
using HourBasket.Core;
using HourBasket.Database;
using HourBasket.Presentation;

const int Days = 365;
const int SessionsPerDay = 600;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var folder = Directory.CreateTempSubdirectory("hourbasket-benchmark-").FullName;
try
{
    var path = Path.Combine(folder, "hourbasket.db");
    using (var database = new UsageDatabase(path))
    {
        var midnight = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        var (saves, count) = Fill(database, midnight);
        Console.WriteLine($"{Days} days, {count:N0} app and website sessions");
        Console.WriteLine($"Saving one session: {saves.TotalMicroseconds / count:0} µs in batches of a day");

        var usage = new UsageService(
            database, new FixedClock(midnight.AddHours(12)), TimeZoneInfo.Utc, DayOfWeek.Monday);
        Measure("Dashboard", () => usage.GetDashboard());
        Measure("Applications", () => usage.GetApps(default));
        Measure("Websites", () => usage.GetWebsites(default, "", null));
        Measure("Timeline, one day", () => usage.GetTimeline(usage.Today.AddDays(-1), includeShort: false));
        Measure("App history", () => usage.GetAppHistory("app3"));
        Measure("Report, one month", () => usage.GetReport(usage.GetPeriod(PeriodKind.Month, usage.Today.AddDays(-40))));

        var clock = Stopwatch.StartNew();
        const int Saves = 200;
        for (var i = 0; i < Saves; i++)
        {
            var start = midnight.AddHours(13).AddSeconds(i * 30);
            database.Save(new SessionBatch(
                [new UsageSession(Guid.NewGuid(), new AppIdentity("app1", "App 1", null), start, start.AddSeconds(30))], [], []));
        }

        Console.WriteLine($"Saving once, as the tracker does every 30 s: {clock.Elapsed.TotalMilliseconds / Saves:0.00} ms");
    }

    Console.WriteLine($"Database: {new FileInfo(path).Length / 1024.0 / 1024:0.0} MB");
}
finally
{
    Directory.Delete(folder, recursive: true);
}

static void Measure(string name, Func<object> query)
{
    const int Runs = 15;
    var clock = Stopwatch.StartNew();
    query();
    var first = clock.Elapsed;
    var times = Enumerable.Range(0, Runs).Select(_ =>
    {
        clock.Restart();
        query();
        return clock.Elapsed.TotalMilliseconds;
    }).Order().ToList();
    Console.WriteLine($"{name}: first {first.TotalMilliseconds:0} ms, then median {times[Runs / 2]:0} ms, slowest {times[^1]:0} ms");
}

static (TimeSpan Time, int Count) Fill(UsageDatabase database, DateTimeOffset end)
{
    var random = new Random(1);
    var apps = Enumerable.Range(0, 40).Select(i => new AppIdentity($"app{i}", $"App {i}", $@"C:\Apps\app{i}.exe")).ToList();
    var clock = new Stopwatch();
    var count = 0;
    for (var day = 0; day < Days; day++)
    {
        var time = end.AddDays(day - Days + 1).AddHours(-16);
        var usage = new List<UsageSession>();
        var websites = new List<WebsiteSession>();
        for (var i = 0; i < SessionsPerDay; i++)
        {
            var app = apps[Math.Min(random.Next(apps.Count), random.Next(apps.Count))];
            var stop = time.AddSeconds(random.Next(5, 110));
            var session = new UsageSession(Guid.NewGuid(), app, time, stop);
            usage.Add(session);
            if (app == apps[0] || app == apps[1] || i % 3 == 0)
            {
                websites.Add(new WebsiteSession(Guid.NewGuid(), session.Id, $"site{random.Next(400)}.example", time, stop));
            }

            time = stop;
        }

        count += usage.Count + websites.Count;
        clock.Start();
        database.Save(new SessionBatch(usage, websites, []));
        clock.Stop();
    }

    return (clock.Elapsed, count);
}

internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

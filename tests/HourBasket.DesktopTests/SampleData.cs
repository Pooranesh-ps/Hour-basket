using HourBasket.Core;
using HourBasket.Database;

namespace HourBasket.DesktopTests;

/// <summary>Made-up activity for testing the interface and taking screenshots. The app never uses it.</summary>
internal static class SampleData
{
    private static readonly AppIdentity Code = new("Code", "Visual Studio Code", null);
    private static readonly AppIdentity Edge = new(
        "msedge", "Microsoft Edge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe");
    private static readonly AppIdentity Explorer = new("explorer", "Windows Explorer", @"C:\Windows\explorer.exe");
    private static readonly AppIdentity Paint = new("charmap", "Character Map", @"C:\Windows\System32\charmap.exe");
    private static readonly AppIdentity Terminal = new("cmd", "Windows Command Processor", @"C:\Windows\System32\cmd.exe");

    private static readonly string[] Domains =
        ["github.com", "youtube.com", "stackoverflow.com", "learn.microsoft.com", "reddit.com", "docs.google.com"];

    public static void Fill(UsageDatabase database, DateTime now)
    {
        var random = new Random(7);
        AppIdentity[] apps = [Code, Edge, Code, Edge, Terminal, Explorer, Edge, Paint, Code];
        for (var day = 0; day < 40; day++)
        {
            var date = now.Date.AddDays(-day);
            var isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var time = date.AddHours(isWeekend ? 11 : 8.6);
            if (day == 0 && time > now.AddHours(-4))
            {
                time = now.AddHours(-4) > date ? now.AddHours(-4) : date; // Today is never empty, however early the tests run.
            }

            var end = date.AddHours(isWeekend ? 16 : 19);
            var usage = new List<UsageSession>();
            var websites = new List<WebsiteSession>();
            var idle = new List<IdleSession>();
            for (var i = 0; time < end; i++)
            {
                var app = apps[(i + day) % apps.Length];
                var length = TimeSpan.FromMinutes(app == Code ? random.Next(20, 70) : random.Next(4, 35));
                var stop = time + length;
                if (stop > now)
                {
                    break;
                }

                var session = new UsageSession(Guid.NewGuid(), app, ToUtc(time), ToUtc(stop));
                usage.Add(session);
                if (app == Edge)
                {
                    var visit = time;
                    while (visit < stop)
                    {
                        var leave = visit.AddMinutes(random.Next(3, 15));
                        leave = leave > stop ? stop : leave;
                        var domain = Domains[Math.Min(random.Next(Domains.Length), random.Next(Domains.Length))];
                        websites.Add(new WebsiteSession(Guid.NewGuid(), session.Id, domain, ToUtc(visit), ToUtc(leave)));
                        visit = leave;
                    }
                }

                time = stop;
                if (random.Next(4) == 0)
                {
                    var back = time.AddMinutes(random.Next(5, 40));
                    if (back < now)
                    {
                        idle.Add(new IdleSession(Guid.NewGuid(), ToUtc(time), ToUtc(back)));
                    }

                    time = back;
                }
            }

            database.Save(new SessionBatch(usage, websites, idle));
        }
    }

    private static DateTimeOffset ToUtc(DateTime local) => new DateTimeOffset(local).ToUniversalTime();
}

using HourBasket.Core;

namespace HourBasket.UnitTests;

public class TrackingServiceTests
{
    private const int BraveProfile1 = 1;
    private const int BraveProfile2 = 2;
    private const int ChromeProfile = 3;

    private static readonly AppIdentity Brave = new("brave", "Brave Browser", null);
    private static readonly AppIdentity Chrome = new("chrome", "Google Chrome", null);
    private static readonly AppIdentity Code = new("Code", "Visual Studio Code", null);

    private readonly FakeClock _clock = new();
    private readonly FakeSource _source = new() { App = Brave };
    private readonly FakeStore _store = new();
    private readonly BrowserTabs _browsers = new();
    private readonly TrackingService _service;
    private long _sequence;

    public TrackingServiceTests() =>
        _service = new TrackingService(_source, _store, _browsers, new TrackingOptions(), _clock);

    [Fact]
    public void Writes_are_batched()
    {
        Run(seconds: 121);

        Assert.Equal(4, _store.SaveCount);
    }

    [Fact]
    public void The_running_session_is_saved_so_a_crash_loses_little()
    {
        Run(seconds: 45);

        Assert.Equal([("brave", 30)], _store.Apps);
    }

    [Fact]
    public void A_failed_save_is_retried_without_losing_sessions()
    {
        var failures = 0;
        _service.SaveFailed += _ => failures++;

        _store.IsBroken = true;
        Run(20);
        _source.App = Code;
        Run(20);
        _store.IsBroken = false;
        Run(30);

        Assert.Equal(1, failures);
        Assert.Equal(["brave", "Code"], _store.Apps.Select(app => app.Name));
    }

    [Fact]
    public void Stopping_saves_up_to_that_moment()
    {
        Run(10);
        _service.Stop();

        Assert.Equal([("brave", 10)], _store.Apps);
    }

    [Fact]
    public void Paused_time_is_not_recorded()
    {
        Run(10);
        _service.ApplyOptions(_service.Options with { IsPaused = true });
        Run(100);
        _service.ApplyOptions(_service.Options with { IsPaused = false });
        Run(5);
        _service.Stop();

        Assert.Equal([("brave", 10), ("brave", 5)], _store.Apps);
    }

    [Fact]
    public void An_excluded_app_leaves_no_trace()
    {
        _service.ApplyOptions(_service.Options with
        {
            ExcludedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CODE" },
        });
        Run(10);
        _source.App = Code;
        Run(50);
        _source.App = Brave;
        Run(5);
        _service.Stop();

        Assert.Equal([("brave", 10), ("brave", 5)], _store.Apps);
    }

    [Fact]
    public void An_excluded_website_counts_as_browser_time_only()
    {
        _service.ApplyOptions(_service.Options with { ExcludedDomains = new HashSet<string> { "example.com" } });
        _browsers.Connect(BraveProfile1, "brave");
        Report(BraveProfile1, "mail.example.com");
        Run(10);
        Report(BraveProfile1, "github.com");
        Run(5);
        _service.Stop();

        Assert.Equal([("brave", 15)], _store.Apps);
        Assert.Equal([("github.com", 5)], _store.Websites);
    }

    [Fact]
    public void Without_the_extension_a_browser_is_an_ordinary_app()
    {
        Run(60);
        _service.Stop();

        Assert.Equal([("brave", 60)], _store.Apps);
        Assert.Empty(_store.Websites);
    }

    [Fact]
    public void Switching_tabs_splits_website_time_but_not_browser_time()
    {
        _browsers.Connect(BraveProfile1, "brave");
        Report(BraveProfile1, "youtube.com");
        Run(20);
        Report(BraveProfile1, "github.com");
        Run(10);
        _service.Stop();

        Assert.Equal([("brave", 30)], _store.Apps);
        Assert.Equal([("youtube.com", 20), ("github.com", 10)], _store.Websites);
    }

    [Fact]
    public void A_browser_in_the_background_gets_no_website_time()
    {
        _browsers.Connect(ChromeProfile, "chrome");
        Report(ChromeProfile, "youtube.com");
        _source.App = Code;
        Run(60);
        _service.Stop();

        Assert.Empty(_store.Websites);
    }

    [Fact]
    public void Each_browser_keeps_its_own_website()
    {
        _browsers.Connect(BraveProfile1, "brave");
        _browsers.Connect(ChromeProfile, "chrome");
        Report(BraveProfile1, "github.com");
        Report(ChromeProfile, "youtube.com");
        Run(10);
        _source.App = Chrome;
        Run(20);
        _service.Stop();

        Assert.Equal([("github.com", 10), ("youtube.com", 20)], _store.Websites);
    }

    [Fact]
    public void The_profile_with_the_focused_window_wins()
    {
        _browsers.Connect(BraveProfile1, "brave");
        _browsers.Connect(BraveProfile2, "brave");
        Report(BraveProfile1, "github.com");
        Report(BraveProfile2, null);
        Run(10);
        Report(BraveProfile2, "youtube.com");
        Report(BraveProfile1, null);
        Run(20);
        _service.Stop();

        Assert.Equal([("github.com", 10), ("youtube.com", 20)], _store.Websites);
    }

    [Fact]
    public void A_browser_prompt_does_not_stop_website_time()
    {
        const long Main = 1, Prompt = 2, OtherWindow = 3;
        _browsers.Connect(BraveProfile1, "brave");
        _source.Window = new ForegroundWindow(Main, Main);
        Report(BraveProfile1, "github.com");
        Run(10);

        _source.Window = new ForegroundWindow(Prompt, Main);
        Report(BraveProfile1, null);
        Run(20);

        // A private window is not a prompt, and a prompt of a private window is not the page's.
        _source.Window = new ForegroundWindow(OtherWindow, OtherWindow);
        Run(10);
        _source.Window = new ForegroundWindow(Prompt, OtherWindow);
        Run(10);
        _service.Stop();

        Assert.Equal([("github.com", 30)], _store.Websites);
        Assert.Equal([("brave", 50)], _store.Apps);
    }

    [Fact]
    public void Website_time_ends_when_the_extension_disconnects()
    {
        _browsers.Connect(BraveProfile1, "brave");
        Report(BraveProfile1, "github.com");
        Run(10);
        _browsers.Disconnect(BraveProfile1);
        Run(50);
        _service.Stop();

        Assert.Equal([("brave", 60)], _store.Apps);
        Assert.Equal([("github.com", 10)], _store.Websites);
    }

    [Fact]
    public void Repeated_and_late_messages_are_ignored()
    {
        _browsers.Connect(BraveProfile1, "brave");

        Assert.True(_browsers.Update(BraveProfile1, 5, "github.com"));
        Assert.False(_browsers.Update(BraveProfile1, 5, "youtube.com"));
        Assert.False(_browsers.Update(BraveProfile1, 4, "youtube.com"));
        Assert.Equal("github.com", _browsers.GetDomain("BRAVE"));
    }

    [Fact]
    public void Discarding_forgets_unsaved_time()
    {
        Run(20);
        _service.Discard();
        Run(5);
        _service.Stop();

        Assert.Equal([("brave", 5)], _store.Apps);
    }

    private void Report(int connection, string? domain)
    {
        _browsers.Update(connection, _sequence++, domain);
        _service.Tick();
    }

    private void Run(int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            _service.Tick();
            _clock.Now += TimeSpan.FromSeconds(1);
        }

        _service.Tick();
    }

    private sealed class FakeStore : ISessionStore
    {
        private readonly Dictionary<Guid, UsageSession> _usage = [];
        private readonly Dictionary<Guid, WebsiteSession> _websites = [];

        public bool IsBroken { get; set; }

        public int SaveCount { get; private set; }

        public IEnumerable<(string Name, int Seconds)> Apps => _usage.Values
            .Where(s => s.Duration > TimeSpan.Zero)
            .OrderBy(s => s.Start)
            .Select(s => (s.App.ProcessName, (int)s.Duration.TotalSeconds));

        public IEnumerable<(string Name, int Seconds)> Websites => _websites.Values
            .Where(s => s.Duration > TimeSpan.Zero)
            .OrderBy(s => s.Start)
            .Select(s => (s.Domain, (int)s.Duration.TotalSeconds));

        public void Save(SessionBatch batch)
        {
            if (IsBroken)
            {
                throw new IOException("Disk full");
            }

            SaveCount++;
            foreach (var session in batch.Usage)
            {
                _usage[session.Id] = session;
            }

            foreach (var session in batch.Websites)
            {
                _websites[session.Id] = session;
            }
        }
    }
}

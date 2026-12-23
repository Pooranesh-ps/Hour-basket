using System.Collections.Concurrent;
using System.IO.Pipelines;
using System.IO.Pipes;
using System.Net;
using System.Text;
using System.Text.Json;
using TimeTrace.BrowserBridge;
using TimeTrace.Core;
using TimeTrace.Core.Messaging;

namespace TimeTrace.UnitTests;

/// <summary>Runs the real browser host against the real pipe server.</summary>
public sealed class BrowserHostTests : IAsyncDisposable
{
    private readonly string _pipeName = $"timetrace-test-{Guid.NewGuid():N}";
    private readonly Pipe _toHost = new();
    private readonly Pipe _fromHost = new();
    private readonly RecordingHandler _handler = new();
    private readonly BrowserHost _host;
    private readonly Task _running;

    public BrowserHostTests()
    {
        _host = new BrowserHost(_toHost.Reader.AsStream(), _fromHost.Writer.AsStream(), _pipeName);
        _running = _host.RunAsync();
    }

    private static CancellationToken Timeout => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await _toHost.Writer.CompleteAsync();
        await _running;
        _host.Dispose();
    }

    [Fact]
    public async Task Tab_changes_reach_the_tracker_and_the_status_comes_back()
    {
        await using var server = StartServer();
        await WaitForStatusAsync(connected: true);

        await SendAsync("""{"type":"tab","sequence":1,"domain":"www.GitHub.com"}""");

        Assert.Equal(new TrackerRequest(RequestType.Tab, 1, "github.com"), await _handler.NextTabAsync());
    }

    [Fact]
    public async Task The_tab_is_sent_again_when_the_tracker_starts_late()
    {
        await WaitForStatusAsync(connected: false);
        await SendAsync("""{"type":"tab","sequence":7,"domain":"github.com"}""");

        await using var server = StartServer();

        Assert.Equal(new TrackerRequest(RequestType.Tab, 7, "github.com"), await _handler.NextTabAsync());
    }

    [Fact]
    public async Task The_tab_is_sent_again_when_the_tracker_restarts()
    {
        await using (StartServer())
        {
            await WaitForStatusAsync(connected: true);
            await SendAsync("""{"type":"tab","sequence":1,"domain":"github.com"}""");
            await _handler.NextTabAsync();
        }

        await WaitForStatusAsync(connected: false);
        await using var restarted = StartServer();

        Assert.Equal("github.com", (await _handler.NextTabAsync()).Domain);
    }

    [Theory]
    [InlineData("""{"type":"clear"}""")]
    [InlineData("""{"type":"quit"}""")]
    [InlineData("""{"type":"run","command":"calc.exe"}""")]
    [InlineData("""{"type":"tab","sequence":-1,"domain":"github.com"}""")]
    [InlineData("""{"type":"tab","type":"quit"}""")]
    [InlineData("not json")]
    [InlineData("[]")]
    public async Task Anything_else_an_extension_sends_is_dropped(string message)
    {
        await using var server = StartServer();
        await WaitForStatusAsync(connected: true);

        await SendAsync(message);
        await SendAsync("""{"type":"tab","sequence":2,"domain":"https://github.com/secret"}""");

        // The next request to arrive is the valid one, with the full address removed.
        Assert.Equal(new TrackerRequest(RequestType.Tab, 2, null), await _handler.NextTabAsync());
        Assert.All(_handler.Seen, type => Assert.True(type is RequestType.Tab or RequestType.Status));
    }

    [Fact]
    public async Task An_oversized_message_ends_the_host()
    {
        await _toHost.Writer.WriteAsync(new byte[] { 0xFF, 0xFF, 0xFF, 0x7F }, Timeout);

        await _running.WaitAsync(TimeSpan.FromSeconds(10), Timeout);
    }

    [Fact]
    public async Task Closing_the_browser_disconnects_from_the_tracker()
    {
        await using var server = StartServer();
        await WaitForStatusAsync(connected: true);

        await _toHost.Writer.CompleteAsync();

        await _handler.Disconnected.Task.WaitAsync(TimeSpan.FromSeconds(10), Timeout);
    }

    [Fact]
    public async Task The_dashboard_gets_null_when_the_tracker_is_not_running() =>
        Assert.Null(await new TrackerClient($"missing-{Guid.NewGuid():N}").SendAsync(RequestType.Status));

    [Fact]
    public async Task The_dashboard_gets_the_status()
    {
        await using var server = StartServer();

        var status = await new TrackerClient(_pipeName).SendAsync(RequestType.Status);

        Assert.Equal(["brave"], status?.ConnectedBrowsers);
    }

    private TrackerServer StartServer()
    {
        var server = new TrackerServer(_pipeName, _handler);
        server.Start();
        return server;
    }

    private async Task SendAsync(string json) =>
        await Framing.WriteAsync(_toHost.Writer.AsStream(leaveOpen: true), Encoding.UTF8.GetBytes(json), Timeout);

    private async Task WaitForStatusAsync(bool connected)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Timeout);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (true)
        {
            var frame = await Framing.ReadAsync(_fromHost.Reader.AsStream(leaveOpen: true), limit.Token);
            var status = JsonSerializer.Deserialize(frame!, MessageJson.Default.ExtensionStatus);
            if (status!.IsConnected == connected)
            {
                return;
            }
        }
    }

    private sealed class RecordingHandler : ITrackerRequestHandler
    {
        private readonly BlockingCollection<TrackerRequest> _tabs = [];

        public ConcurrentBag<RequestType> Seen { get; } = [];

        public TaskCompletionSource Disconnected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnConnected(int connectionId, NamedPipeServerStream pipe)
        {
        }

        public void OnBrowserConnected(int connectionId, IPEndPoint client)
        {
        }

        public Task<TrackerStatus> HandleAsync(int connectionId, TrackerRequest request)
        {
            Seen.Add(request.Type);
            if (request.Type == RequestType.Tab)
            {
                _tabs.Add(request);
            }

            return Task.FromResult(new TrackerStatus(false, false, "Secret app", ["brave"]));
        }

        public void OnDisconnected(int connectionId) => Disconnected.TrySetResult();

        public Task<TrackerRequest> NextTabAsync() => Task.Run(() =>
            _tabs.TryTake(out var tab, TimeSpan.FromSeconds(15)) ? tab : throw new TimeoutException());
    }
}

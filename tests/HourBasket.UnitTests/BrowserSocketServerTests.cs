using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using HourBasket.Core.Messaging;

namespace HourBasket.UnitTests;

public sealed class BrowserSocketServerTests : IAsyncDisposable
{
    private const string Extension = "chrome-extension://hehiemlbejcicipbijlmaaijekijdaeg";

    private readonly Handler _handler = new();
    private readonly BrowserSocketServer _server;

    public BrowserSocketServerTests()
    {
        _server = new BrowserSocketServer(_handler, [0]);
        _server.Start();
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Theory]
    [InlineData(Extension)]
    [InlineData("moz-extension://5b6f3b5e-6f0a-4a53-8a4e-0c7a4f1f2a11")]
    public async Task The_extension_reports_a_domain_and_learns_only_the_status(string origin)
    {
        using var socket = await ConnectAsync(origin);

        Assert.Equal(
            """{"isConnected":true,"isPaused":true}""",
            await AskAsync(socket, """{"type":"tab","sequence":1,"domain":"WWW.Example.com"}"""));
        Assert.Equal(new TrackerRequest(RequestType.Tab, 1, "example.com"), Assert.Single(_handler.Requests));

        socket.Abort();
        await _handler.Disconnected.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("null")]
    [InlineData("http://127.0.0.1")]
    [InlineData("chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(null)]
    public async Task Websites_and_other_programs_are_refused(string? origin)
    {
        await Assert.ThrowsAsync<WebSocketException>(() => ConnectAsync(origin));
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Another_users_browser_is_refused()
    {
        _handler.IsOtherUser = true;
        await Assert.ThrowsAsync<WebSocketException>(() => ConnectAsync(Extension));
    }

    [Theory]
    [InlineData("""{"type":"quit"}""")]
    [InlineData("""{"type":"clear"}""")]
    [InlineData("""{"type":"tab","sequence":-1}""")]
    [InlineData("not json")]
    public async Task Any_other_request_ends_the_connection(string message)
    {
        using var socket = await ConnectAsync(Extension);
        await SendAsync(socket, message);

        await Assert.ThrowsAnyAsync<WebSocketException>(async () => await socket.ReceiveAsync(new byte[100], TestContext.Current.CancellationToken));
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task An_oversized_message_ends_the_connection()
    {
        using var socket = await ConnectAsync(Extension);
        await SendAsync(socket, new string('x', 10_000));

        await Assert.ThrowsAnyAsync<WebSocketException>(async () => await socket.ReceiveAsync(new byte[100], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_next_port_is_used_when_one_is_taken()
    {
        await using var second = new BrowserSocketServer(_handler, [_server.Port!.Value, 0]);
        second.Start();

        Assert.NotNull(second.Port);
        Assert.NotEqual(_server.Port, second.Port);
    }

    [Fact]
    public void It_listens_on_this_computer_only()
    {
        using var client = new TcpClient();
        var other = Dns.GetHostAddresses(Dns.GetHostName(), AddressFamily.InterNetwork).FirstOrDefault(address => !IPAddress.IsLoopback(address));
        Assert.SkipWhen(other is null, "This computer has no other address.");
        Assert.ThrowsAny<SocketException>(() => client.Connect(other!, _server.Port!.Value));
    }

    private async Task<ClientWebSocket> ConnectAsync(string? origin)
    {
        var socket = new ClientWebSocket();
        if (origin is not null)
        {
            socket.Options.SetRequestHeader("Origin", origin);
        }

        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{_server.Port}/hourbasket"), TestContext.Current.CancellationToken);
        return socket;
    }

    private static async Task<string> AskAsync(ClientWebSocket socket, string message)
    {
        await SendAsync(socket, message);
        var buffer = new byte[1000];
        var answer = await socket.ReceiveAsync(buffer, TestContext.Current.CancellationToken);
        return Encoding.UTF8.GetString(buffer, 0, answer.Count);
    }

    private static Task SendAsync(ClientWebSocket socket, string message) => socket.SendAsync(
        Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, TestContext.Current.CancellationToken);

    private sealed class Handler : ITrackerRequestHandler
    {
        public ConcurrentQueue<TrackerRequest> Requests { get; } = [];

        public TaskCompletionSource Disconnected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnConnected(int connectionId, NamedPipeServerStream pipe)
        {
        }

        public bool IsOtherUser { get; set; }

        public bool TryConnectBrowser(int connectionId, IPEndPoint client) => !IsOtherUser;

        public Task<TrackerStatus> HandleAsync(int connectionId, TrackerRequest request)
        {
            Requests.Enqueue(request);
            return Task.FromResult(new TrackerStatus(IsPaused: true, IsIdle: false, "Secret app", ["chrome"]));
        }

        public void OnDisconnected(int connectionId) => Disconnected.TrySetResult();
    }
}

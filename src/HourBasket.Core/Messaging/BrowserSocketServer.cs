using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HourBasket.Core.Messaging;

/// <summary>
/// Lets the browser extension connect directly, for packages from the Microsoft Store. Those can't
/// register a browser host, because Windows hides their registry entries from browsers.
/// </summary>
/// <remarks>
/// It listens on this computer only. Browsers state which page or extension a connection comes from
/// and don't let it be changed, so websites are refused. As with the browser host, only the current
/// tab and status requests get through, and the answer never mentions apps.
/// </remarks>
public sealed class BrowserSocketServer(ITrackerRequestHandler handler, IReadOnlyList<int> ports) : IAsyncDisposable
{
    /// <summary>The extension tries these in the same order. A second is there in case another program has the first.</summary>
    public static readonly IReadOnlyList<int> DefaultPorts = [47821, 47822, 47823];

    // The ID follows from the key in the extension's manifest. Firefox makes up a new one for every installation.
    private const string ChromiumOrigin = "chrome-extension://hehiemlbejcicipbijlmaaijekijdaeg";
    private const string FirefoxOrigin = "moz-extension://";
    private const string Path = "/hourbasket";

    private const int MaxHeaderLength = 8 * 1024;
    private const int MaxMessageLength = 4 * 1024;
    private const int MaxConnections = 32;

    private readonly CancellationTokenSource _stop = new();
    private TcpListener? _listener;
    private Task _accepting = Task.CompletedTask;
    private int _connections;

    // Counts down, so these never equal the numbers of the pipe's connections.
    private int _lastConnectionId;

    /// <summary>The port in use, or null if every one was taken.</summary>
    public int? Port { get; private set; }

    public void Start()
    {
        foreach (var port in ports)
        {
            var listener = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
            try
            {
                listener.Start();
            }
            catch (SocketException)
            {
                listener.Dispose();
                continue;
            }

            _listener = listener;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _accepting = AcceptAsync(listener);
            return;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _accepting.ConfigureAwait(false);
        _listener?.Dispose();
        _stop.Dispose();
    }

    private async Task AcceptAsync(TcpListener listener)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
                _ = ServeAsync(client, --_lastConnectionId);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (SocketException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200)).ConfigureAwait(false);
            }
        }
    }

    private async Task ServeAsync(TcpClient client, int connectionId)
    {
        using var _ = client;
        var isConnected = false;
        try
        {
            if (Interlocked.Increment(ref _connections) > MaxConnections)
            {
                return;
            }

            var stream = client.GetStream();
            if (!await AcceptHandshakeAsync(stream, () => isConnected = handler.TryConnectBrowser(
                connectionId, (IPEndPoint)client.Client.RemoteEndPoint!)).ConfigureAwait(false))
            {
                return;
            }

            using var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true });
            await AnswerAsync(socket, connectionId).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception
            is IOException or WebSocketException or OperationCanceledException or SocketException)
        {
            // The browser closed, sent something invalid, or the tracker is closing.
        }
        finally
        {
            Interlocked.Decrement(ref _connections);
            if (isConnected)
            {
                handler.OnDisconnected(connectionId);
            }
        }
    }

    private async Task AnswerAsync(WebSocket socket, int connectionId)
    {
        var buffer = new byte[MaxMessageLength];
        while (true)
        {
            var length = 0;
            ValueWebSocketReceiveResult received;
            do
            {
                if (length == buffer.Length)
                {
                    return; // Real messages are far smaller.
                }

                received = await socket.ReceiveAsync(buffer.AsMemory(length), _stop.Token).ConfigureAwait(false);
                if (received.MessageType != WebSocketMessageType.Text)
                {
                    return;
                }

                length += received.Count;
            }
            while (!received.EndOfMessage);

            var request = MessageJson.ParseRequest(buffer.AsSpan(0, length)) switch
            {
                { Type: RequestType.Tab, Sequence: >= 0 } tab => tab with { Domain = Domains.Normalize(tab.Domain) },
                { Type: RequestType.Status } => new TrackerRequest(RequestType.Status),
                _ => null,
            };
            if (request is null)
            {
                return;
            }

            var status = await handler.HandleAsync(connectionId, request).ConfigureAwait(false);
            await socket.SendAsync(
                JsonSerializer.SerializeToUtf8Bytes(
                    new ExtensionStatus(IsConnected: true, status.IsPaused), MessageJson.Default.ExtensionStatus),
                WebSocketMessageType.Text,
                endOfMessage: true,
                _stop.Token).ConfigureAwait(false);
        }
    }

    /// <summary>Reads the browser's request to connect, and accepts it only from the extension.</summary>
    private async Task<bool> AcceptHandshakeAsync(NetworkStream stream, Func<bool> connect)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        var buffer = ArrayPool<byte>.Shared.Rent(MaxHeaderLength);
        try
        {
            var length = 0;
            while (!buffer.AsSpan(0, length).EndsWith("\r\n\r\n"u8))
            {
                var read = length == MaxHeaderLength
                    ? 0
                    : await stream.ReadAsync(buffer.AsMemory(length, MaxHeaderLength - length), limit.Token).ConfigureAwait(false);
                if (read == 0)
                {
                    return false;
                }

                length += read;
            }

            var lines = Encoding.ASCII.GetString(buffer, 0, length).Split("\r\n");
            var key = Find(lines, "Sec-WebSocket-Key");
            var isAllowed = lines[0] == $"GET {Path} HTTP/1.1"
                && string.Equals(Find(lines, "Upgrade"), "websocket", StringComparison.OrdinalIgnoreCase)
                && Find(lines, "Sec-WebSocket-Version") == "13"
                && key is not null
                && Find(lines, "Origin") is { } origin
                && (origin == ChromiumOrigin || origin.StartsWith(FirefoxOrigin, StringComparison.Ordinal))
                && connect();
            await stream.WriteAsync(
                isAllowed
                    ? Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {GetAnswer(key!)}\r\n\r\n")
                    : "HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(),
                limit.Token).ConfigureAwait(false);
            return isAllowed;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static string? Find(string[] lines, string name) =>
        lines.FirstOrDefault(line => line.StartsWith(name, StringComparison.OrdinalIgnoreCase) && line.Length > name.Length && line[name.Length] == ':')
            ?[(name.Length + 1)..].Trim();

    // The protocol (RFC 6455) asks for SHA-1 here. It only shows that the server speaks WebSocket.
#pragma warning disable CA5350
    private static string GetAnswer(string key) =>
        Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
#pragma warning restore CA5350
}

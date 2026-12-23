using System.IO.Pipes;
using System.Net;
using System.Text.Json;

namespace HourBasket.Core.Messaging;

/// <summary>Handles requests that arrive at the tracker. Calls can come from several threads.</summary>
public interface ITrackerRequestHandler
{
    void OnConnected(int connectionId, NamedPipeServerStream pipe);

    /// <param name="client">The browser's side of a direct connection.</param>
    /// <returns>False to refuse it, for a browser that another Windows user runs.</returns>
    bool TryConnectBrowser(int connectionId, IPEndPoint client);

    Task<TrackerStatus> HandleAsync(int connectionId, TrackerRequest request);

    void OnDisconnected(int connectionId);
}

/// <summary>Accepts connections from the dashboard and browser hosts of the same Windows user.</summary>
public sealed class TrackerServer(string pipeName, ITrackerRequestHandler handler) : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task _accepting = Task.CompletedTask;
    private int _lastConnectionId;

    public void Start() => _accepting = AcceptAsync();

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _accepting.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                _ = ServeAsync(pipe, ++_lastConnectionId);
            }
            catch (OperationCanceledException)
            {
                pipe?.Dispose();
            }
            catch (IOException)
            {
                // The client left before it was accepted. Pause briefly so a lasting fault can't spin.
                pipe?.Dispose();
                await Task.Delay(TimeSpan.FromMilliseconds(200)).ConfigureAwait(false);
            }
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, int connectionId)
    {
        await using var _ = pipe.ConfigureAwait(false);
        try
        {
            handler.OnConnected(connectionId, pipe);
            while (await Framing.ReadAsync(pipe, _stop.Token).ConfigureAwait(false) is { } frame)
            {
                if (MessageJson.ParseRequest(frame) is not { } request)
                {
                    return;
                }

                var status = await handler.HandleAsync(connectionId, request).ConfigureAwait(false);
                await Framing.WriteAsync(
                    pipe,
                    JsonSerializer.SerializeToUtf8Bytes(status, MessageJson.Default.TrackerStatus),
                    _stop.Token).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or OperationCanceledException)
        {
            // The client vanished, sent something invalid, or the tracker is closing.
        }
        finally
        {
            handler.OnDisconnected(connectionId);
        }
    }
}

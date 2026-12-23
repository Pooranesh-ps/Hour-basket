using System.IO.Pipes;
using System.Text.Json;
using TimeTrace.Core;
using TimeTrace.Core.Messaging;

namespace TimeTrace.BrowserBridge;

/// <summary>
/// Passes messages between one browser and the tracker. The browser starts it and talks over
/// standard input and output. The tracker may start, stop or restart at any time.
/// </summary>
/// <remarks>
/// Only tab and status messages get through, rebuilt from checked values, so an extension can't
/// send the tracker any other request.
/// </remarks>
public sealed class BrowserHost(Stream input, Stream output, string pipeName) : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);

    private readonly SemaphoreSlim _writeToBrowser = new(1, 1);
    private readonly SemaphoreSlim _writeToTracker = new(1, 1);

    private NamedPipeClientStream? _tracker;
    private TrackerRequest? _lastTab;

    /// <summary>Runs until the browser closes its side.</summary>
    public async Task RunAsync()
    {
        using var stop = new CancellationTokenSource();
        var tracker = KeepConnectedAsync(stop.Token);
        try
        {
            while (await Framing.ReadAsync(input, stop.Token).ConfigureAwait(false) is { } frame)
            {
                await HandleBrowserMessageAsync(frame, stop.Token).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            // The browser crashed or sent something that is not a message. Either way, this is over.
        }

        await stop.CancelAsync().ConfigureAwait(false);
        await tracker.ConfigureAwait(false);
    }

    public void Dispose()
    {
        _writeToBrowser.Dispose();
        _writeToTracker.Dispose();
    }

    private async Task HandleBrowserMessageAsync(byte[] frame, CancellationToken cancellationToken)
    {
        await File.AppendAllTextAsync(Path.Combine(AppPaths.ForCurrentUser().DataFolder, "host.log"), $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} {System.Text.Encoding.UTF8.GetString(frame)}\n", cancellationToken).ConfigureAwait(false);
        switch (MessageJson.ParseRequest(frame))
        {
            case { Type: RequestType.Tab, Sequence: >= 0 } tab:
                var request = new TrackerRequest(RequestType.Tab, tab.Sequence, Domains.Normalize(tab.Domain));
                Volatile.Write(ref _lastTab, request);
                await SendToTrackerAsync(request, cancellationToken).ConfigureAwait(false);
                break;
            case { Type: RequestType.Status }:
                await SendToTrackerAsync(new TrackerRequest(RequestType.Status), cancellationToken)
                    .ConfigureAwait(false);
                break;
        }
    }

    private async Task KeepConnectedAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                try
                {
                    var pipe = TrackerClient.Create(pipeName);
                    await using var _ = pipe.ConfigureAwait(false);
                    await pipe.ConnectAsync(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
                    Volatile.Write(ref _tracker, pipe);

                    // A restarted tracker knows nothing, so tell it the current tab again.
                    await SendToTrackerAsync(
                        Volatile.Read(ref _lastTab) ?? new TrackerRequest(RequestType.Status),
                        cancellationToken).ConfigureAwait(false);
                    await ForwardStatusAsync(pipe, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception
                    is IOException or TimeoutException or InvalidDataException or JsonException or UnauthorizedAccessException)
                {
                    // The tracker is not running, or it just closed.
                }

                Volatile.Write(ref _tracker, null);
                await SendToBrowserAsync(new ExtensionStatus(IsConnected: false, IsPaused: false), cancellationToken)
                    .ConfigureAwait(false);
                await Task.Delay(RetryDelay, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
            // The browser is gone.
        }
    }

    private async Task ForwardStatusAsync(Stream pipe, CancellationToken cancellationToken)
    {
        while (await Framing.ReadAsync(pipe, cancellationToken).ConfigureAwait(false) is { } frame)
        {
            var status = JsonSerializer.Deserialize(frame, MessageJson.Default.TrackerStatus);
            await SendToBrowserAsync(
                new ExtensionStatus(IsConnected: true, status?.IsPaused ?? false), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task SendToTrackerAsync(TrackerRequest request, CancellationToken cancellationToken)
    {
        await _writeToTracker.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _tracker) is { } tracker)
            {
                await Framing.WriteAsync(
                    tracker,
                    JsonSerializer.SerializeToUtf8Bytes(request, MessageJson.Default.TrackerRequest),
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The tracker just closed. The last tab is sent again after reconnecting.
        }
        finally
        {
            _writeToTracker.Release();
        }
    }

    private async Task SendToBrowserAsync(ExtensionStatus status, CancellationToken cancellationToken)
    {
        await _writeToBrowser.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Framing.WriteAsync(
                output,
                JsonSerializer.SerializeToUtf8Bytes(status, MessageJson.Default.ExtensionStatus),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeToBrowser.Release();
        }
    }
}

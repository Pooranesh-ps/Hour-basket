using System.IO.Pipes;
using System.Text.Json;

namespace HourBasket.Core.Messaging;

/// <summary>Sends single requests to the tracker, for the dashboard.</summary>
public sealed class TrackerClient(string pipeName)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    /// <returns>The tracker's status after the request, or null if it is not running.</returns>
    public async Task<TrackerStatus?> SendAsync(RequestType type)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            var pipe = Create(pipeName);
            await using var _ = pipe.ConfigureAwait(false);
            await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);
            await Framing.WriteAsync(
                pipe,
                JsonSerializer.SerializeToUtf8Bytes(new TrackerRequest(type), MessageJson.Default.TrackerRequest),
                timeout.Token).ConfigureAwait(false);

            var reply = await Framing.ReadAsync(pipe, timeout.Token).ConfigureAwait(false);
            return reply is null ? null : JsonSerializer.Deserialize(reply, MessageJson.Default.TrackerStatus);
        }
        catch (Exception exception) when (exception
            is IOException or OperationCanceledException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static NamedPipeClientStream Create(string pipeName) =>
        new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
}

using System.Buffers.Binary;

namespace HourBasket.Core.Messaging;

/// <summary>
/// Reads and writes messages with a 4-byte length in front, as browsers do for Native Messaging.
/// The tracker's pipe uses the same format.
/// </summary>
public static class Framing
{
    /// <summary>Real messages are far smaller. The limit stops a bad sender from using up memory.</summary>
    public const int MaxLength = 64 * 1024;

    /// <returns>The message, or null when the other side has closed the stream.</returns>
    public static async Task<byte[]?> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[4];
        var read = await stream.ReadAtLeastAsync(header, 4, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);
        if (read == 0)
        {
            return null;
        }

        if (read < 4)
        {
            throw new EndOfStreamException();
        }

        var length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length > MaxLength)
        {
            throw new InvalidDataException($"A message of {length} bytes is over the limit.");
        }

        var body = new byte[length];
        await stream.ReadExactlyAsync(body, cancellationToken).ConfigureAwait(false);
        return body;
    }

    public static async Task WriteAsync(Stream stream, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        // One write, so messages stay whole.
        var frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, (uint)body.Length);
        body.CopyTo(frame.AsMemory(4));
        await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}

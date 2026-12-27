using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.CompilerServices;

namespace SongTile.Core.Recognition.Google;

/// <summary>gRPC message framing: a compressed flag, a big-endian length, then the message.</summary>
internal static class GrpcFraming
{
    private const int PrefixBytes = 5;
    private const int MaxMessageBytes = 4 * 1024 * 1024;

    public static async Task WriteAsync(Stream stream, byte[] message, CancellationToken cancellationToken)
    {
        var frame = new byte[PrefixBytes + message.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), message.Length);
        message.CopyTo(frame, PrefixBytes);
        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    public static async IAsyncEnumerable<byte[]> ReadAsync(
        Stream stream, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var prefix = new byte[PrefixBytes];
        while (true)
        {
            var read = await stream.ReadAtLeastAsync(
                prefix, PrefixBytes, throwOnEndOfStream: false, cancellationToken);
            if (read == 0) yield break;
            if (read < PrefixBytes) throw new IOException("The response was cut off.");

            var length = BinaryPrimitives.ReadInt32BigEndian(prefix.AsSpan(1));
            if (length is < 0 or > MaxMessageBytes) throw new IOException("Invalid response length.");

            var message = new byte[length];
            await stream.ReadExactlyAsync(message, cancellationToken);
            yield return prefix[0] == 1 ? Decompress(message) : message;
        }
    }

    private static byte[] Decompress(byte[] data)
    {
        using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int count;
        while ((count = gzip.Read(buffer)) > 0)
        {
            if (output.Length + count > MaxMessageBytes) throw new IOException("Response too large.");
            output.Write(buffer, 0, count);
        }
        return output.ToArray();
    }
}

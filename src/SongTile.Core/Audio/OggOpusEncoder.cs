using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Concentus;
using Concentus.Enums;

namespace SongTile.Core.Audio;

/// <summary>Encodes PCM to Opus inside an Ogg stream (RFC 7845).</summary>
public sealed class OggOpusEncoder
{
    private const int FrameSamples = AudioFormat.SampleRate / 50;   // 20 ms
    private const int GranulesPerFrame = 48000 / 50;                // Ogg Opus counts at 48 kHz
    private const int PacketsPerPage = 10;                          // one page every 200 ms
    private const int Bitrate = 36000;
    private const int MaxPacketBytes = 1275;

    private readonly IOpusEncoder _encoder = OpusCodecFactory.CreateEncoder(
        AudioFormat.SampleRate, AudioFormat.Channels, OpusApplication.OPUS_APPLICATION_AUDIO);
    private readonly OggPageWriter _pages = new(Random.Shared.Next());
    private readonly short[] _frame = new short[FrameSamples];
    private readonly byte[] _packet = new byte[MaxPacketBytes];
    private readonly List<byte[]> _pending = [];
    private int _filled;
    private long _granule;

    public OggOpusEncoder() => _encoder.Bitrate = Bitrate;

    public static async IAsyncEnumerable<byte[]> EncodeStreamAsync(
        IAsyncEnumerable<byte[]> pcm, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var encoder = new OggOpusEncoder();
        var headerSent = false;
        await foreach (var block in pcm.WithCancellation(cancellationToken))
        {
            // Wait for the first block, so a device that fails to open sends nothing.
            if (!headerSent)
            {
                yield return encoder.CreateHeader();
                headerSent = true;
            }
            foreach (var page in encoder.Encode(block))
                yield return page;
        }
    }

    public byte[] CreateHeader()
    {
        var head = new byte[19];
        "OpusHead"u8.CopyTo(head);
        head[8] = 1;                        // version
        head[9] = AudioFormat.Channels;
        BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(10), (ushort)(_encoder.Lookahead * 3));
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(12), AudioFormat.SampleRate);

        byte[] tags = [.. "OpusTags"u8, 8, 0, 0, 0, .. "SongTile"u8, 0, 0, 0, 0];
        return
        [
            .. _pages.Write([head], 0, OggPageFlags.BeginningOfStream),
            .. _pages.Write([tags], 0, OggPageFlags.None),
        ];
    }

    /// <summary>Takes any amount of PCM and returns the pages that are now complete.</summary>
    public IReadOnlyList<byte[]> Encode(ReadOnlySpan<byte> pcm)
    {
        var samples = MemoryMarshal.Cast<byte, short>(pcm);
        var complete = new List<byte[]>();
        while (!samples.IsEmpty)
        {
            var count = Math.Min(FrameSamples - _filled, samples.Length);
            samples[..count].CopyTo(_frame.AsSpan(_filled));
            samples = samples[count..];
            _filled += count;
            if (_filled < FrameSamples) break;

            _filled = 0;
            var size = _encoder.Encode(_frame, FrameSamples, _packet, _packet.Length);
            _pending.Add(_packet[..size]);
            _granule += GranulesPerFrame;
            if (_pending.Count < PacketsPerPage) continue;

            complete.Add(_pages.Write(_pending, _granule, OggPageFlags.None));
            _pending.Clear();
        }
        return complete;
    }
}

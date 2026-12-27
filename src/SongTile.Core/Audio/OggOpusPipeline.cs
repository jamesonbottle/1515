using System.Buffers;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Concentus;
using Concentus.Enums;
using Concentus.Oggfile;

namespace SongTile.Core.Audio;

/// <summary>Encodes PCM to Ogg/Opus on its own thread and hands it over in network-sized chunks.</summary>
public static class OggOpusPipeline
{
    /// <summary>
    /// Takes ownership of <paramref name="pcm"/>. Encoding starts at once and ends when the capture's
    /// stop token fires, whether or not the result is read.
    /// </summary>
    public static IAsyncEnumerable<byte[]> EncodeAsync(IPcmReader pcm)
    {
        ArgumentNullException.ThrowIfNull(pcm);

        // Audio is never written anywhere but this in-memory pipe. One search is small, so the
        // writer is never paused.
        var pipe = new Pipe(new PipeOptions(pauseWriterThreshold: 0));
        _ = Task.Run(() => EncodeToAsync(pcm, pipe.Writer));
        return ReadAsync(pipe.Reader);
    }

    private static async IAsyncEnumerable<byte[]> ReadAsync(
        PipeReader reader, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        try
        {
            while (true)
            {
                var read = await reader.ReadAtLeastAsync(AudioConstants.ChunkBytes, cancellationToken);
                var buffer = read.Buffer;
                while (buffer.Length >= AudioConstants.ChunkBytes || (read.IsCompleted && !buffer.IsEmpty))
                {
                    var size = (int)Math.Min(AudioConstants.ChunkBytes, buffer.Length);
                    var chunk = buffer.Slice(0, size).ToArray();
                    buffer = buffer.Slice(size);
                    yield return chunk;
                }
                reader.AdvanceTo(buffer.Start, buffer.End);
                if (read.IsCompleted) break;
            }
        }
        finally
        {
            await reader.CompleteAsync();
        }
    }

    private static async Task EncodeToAsync(IPcmReader pcm, PipeWriter writer)
    {
        Exception? failure = null;
        try
        {
            using (pcm)
            {
                using var encoder = OpusCodecFactory.CreateEncoder(
                    AudioConstants.SampleRate, AudioConstants.Channels, OpusApplication.OPUS_APPLICATION_AUDIO);
                encoder.Bitrate = AudioConstants.Bitrate;
                encoder.UseVBR = true;
                encoder.UseDTX = false;

                await using var output = writer.AsStream(leaveOpen: true);
                var ogg = new OpusOggWriteStream(encoder, output, leaveOpen: true)
                {
                    MaxAudioLengthPerPage = AudioConstants.MaxPageLength,
                };

                var bytes = new byte[AudioConstants.PcmBlockBytes];
                int count;
                while ((count = pcm.Read(bytes)) > 0)
                {
                    var samples = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(0, count)).ToArray();
                    ogg.WriteSamples(samples, 0, samples.Length);
                    if ((await writer.FlushAsync()).IsCompleted) return;   // nobody is reading
                }
                ogg.Finish();
            }
        }
        catch (Exception ex)
        {
            failure = ex;   // surfaces on the reading side
        }
        finally
        {
            await writer.CompleteAsync(failure);
        }
    }
}

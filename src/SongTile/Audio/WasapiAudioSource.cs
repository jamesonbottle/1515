using System.Runtime.CompilerServices;
using System.Threading.Channels;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using SongTile.Core.Audio;

namespace SongTile.Audio;

/// <summary>Captures the default microphone, or whatever the PC is playing, through WASAPI.</summary>
internal sealed class WasapiAudioSource : IAudioSource
{
    public async IAsyncEnumerable<byte[]> CaptureAsync(
        AudioInput input, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var blocks = Channel.CreateUnbounded<byte[]>();
        using WasapiCapture capture = input == AudioInput.PcPlayback
            ? new WasapiLoopbackCapture()
            : new WasapiCapture();

        // Windows resamples and downmixes to the format we ask for.
        capture.WaveFormat = new WaveFormat(AudioFormat.SampleRate, AudioFormat.BitsPerSample, AudioFormat.Channels);
        capture.DataAvailable += (_, e) => blocks.Writer.TryWrite(e.Buffer.AsSpan(0, e.BytesRecorded).ToArray());
        capture.RecordingStopped += (_, e) => blocks.Writer.TryComplete(e.Exception);
        capture.StartRecording();

        await foreach (var block in blocks.Reader.ReadAllAsync(cancellationToken))
            yield return block;
    }
}

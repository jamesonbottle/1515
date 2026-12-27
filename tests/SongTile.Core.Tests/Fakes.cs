using System.Runtime.CompilerServices;
using SongTile.Core.Audio;
using SongTile.Core.Diagnostics;
using SongTile.Core.Recognition;
using SongTile.Core.Settings;

namespace SongTile.Core.Tests;

internal static class Sample
{
    public static readonly AppSettings Settings = new(ApiKey: "test-key", AndroidCert: new string('A', 40));

    /// <summary>A block of 440 Hz tone, 200 ms by default.</summary>
    public static byte[] Tone(int samples = 3200)
    {
        var pcm = new byte[samples * 2];
        for (var i = 0; i < samples; i++)
        {
            var value = (short)(12000 * Math.Sin(2 * Math.PI * 440 * i / AudioFormat.SampleRate));
            BitConverter.TryWriteBytes(pcm.AsSpan(i * 2), value);
        }
        return pcm;
    }
}

internal sealed class MemorySettingsStore(AppSettings settings) : ISettingsStore
{
    public AppSettings Current { get; private set; } = settings;
    public AppSettings Load() => Current;
    public void Save(AppSettings value) => Current = value;
}

internal sealed class NullLog : IAppLog
{
    public void Error(string message, Exception exception) { }
}

internal sealed class SilentAudioSource : IAudioSource
{
    public async IAsyncEnumerable<byte[]> CaptureAsync(
        AudioInput input, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        yield break;
    }
}

internal sealed class FakeRecognizer(Func<CancellationToken, Task<IReadOnlyList<Song>>> answer) : ISongRecognizer
{
    public Task<IReadOnlyList<Song>> RecognizeAsync(
        Func<CancellationToken, IAsyncEnumerable<byte[]>> audio,
        AppSettings settings,
        CancellationToken cancellationToken) => answer(cancellationToken);
}

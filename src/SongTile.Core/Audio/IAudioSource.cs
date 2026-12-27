namespace SongTile.Core.Audio;

public enum AudioInput
{
    Microphone,
    PcPlayback,
}

public interface IAudioSource
{
    /// <summary>Yields PCM in <see cref="AudioFormat"/> until cancelled.</summary>
    IAsyncEnumerable<byte[]> CaptureAsync(AudioInput input, CancellationToken cancellationToken);
}

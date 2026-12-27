namespace SongTile.Core.Audio;

public static class AudioConstants
{
    public const int SampleRate = 16000;
    public const int BitsPerSample = 16;
    public const int Channels = 1;
    public const int Bitrate = 36000;

    /// <summary>The 5 s default stalls recognition.</summary>
    public static readonly TimeSpan MaxPageLength = TimeSpan.FromMilliseconds(300);

    public const int ChunkBytes = 2048;

    /// <summary>100 ms of 16 kHz mono PCM16.</summary>
    public const int PcmBlockBytes = SampleRate * (BitsPerSample / 8) * Channels / 10;
}

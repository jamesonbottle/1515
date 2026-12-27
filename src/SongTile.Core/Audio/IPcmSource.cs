namespace SongTile.Core.Audio;

public interface IPcmSource
{
    /// <exception cref="Protocol.RecognitionException">There is no usable output device.</exception>
    IPcmStream Open(CancellationToken stop);
}

/// <summary>16 kHz mono PCM16. Used from one thread at a time.</summary>
public interface IPcmStream : IDisposable
{
    /// <summary>Blocks until audio is available. Returns 0 once the token given to Open is cancelled.</summary>
    int Read(byte[] buffer);
}

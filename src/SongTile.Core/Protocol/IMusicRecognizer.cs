namespace SongTile.Core.Protocol;

public interface IMusicRecognizer
{
    /// <summary>Streams Ogg/Opus audio and returns the first match, or null when nothing matched.</summary>
    /// <param name="audio">Chunks of audio, produced at real-time pace.</param>
    /// <param name="credentials">The values sent as request headers.</param>
    /// <param name="audioSent">Called once all the audio is sent and only the answer is awaited.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="RecognitionException">The service could not be used.</exception>
    Task<RecognizedSong?> RecognizeAsync(
        IAsyncEnumerable<byte[]> audio,
        ApiCredentials credentials,
        Action audioSent,
        CancellationToken cancellationToken);
}

public sealed record RecognizedSong(
    string Title,
    string Artist,
    string Album,
    string? ArtworkUrl,
    long? TrackId,
    string? GoogleMid,
    string? YoutubeId);

public enum RecognitionError
{
    NoNetwork,
    Timeout,
    Rejected,
    ChangedResponse,
    NoOutputDevice,
    MissingCredentials,
    Failed,
}

public sealed class RecognitionException(RecognitionError error, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public RecognitionError Error { get; } = error;
}

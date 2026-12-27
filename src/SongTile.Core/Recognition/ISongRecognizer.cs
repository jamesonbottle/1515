using SongTile.Core.Settings;

namespace SongTile.Core.Recognition;

public interface ISongRecognizer
{
    /// <summary>Returns the matches, best first. An empty list means no match.</summary>
    /// <param name="audio">Starts an Ogg/Opus stream that runs until its token is cancelled.</param>
    Task<IReadOnlyList<Song>> RecognizeAsync(
        Func<CancellationToken, IAsyncEnumerable<byte[]>> audio,
        AppSettings settings,
        CancellationToken cancellationToken);
}

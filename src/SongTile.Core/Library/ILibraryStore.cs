using SongTile.Core.Protocol;

namespace SongTile.Core.Library;

public interface ILibraryStore
{
    Task<IReadOnlyList<Song>> GetSongsAsync(CancellationToken cancellationToken);

    /// <summary>Adds a match, or moves the same song to the top.</summary>
    Task<Song> SaveMatchAsync(RecognizedSong match, DateTime matchedAtUtc, CancellationToken cancellationToken);

    Task SetArtworkAsync(int songId, string artworkFile, CancellationToken cancellationToken);

    Task DeleteSongAsync(int songId, CancellationToken cancellationToken);

    Task<AppSettings> GetSettingsAsync(CancellationToken cancellationToken);

    Task SaveSettingsAsync(AppSettings settings, CancellationToken cancellationToken);
}

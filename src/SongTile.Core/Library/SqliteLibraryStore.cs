using SongTile.Core.Protocol;
using SQLite;

namespace SongTile.Core.Library;

/// <summary>Songs and settings in one SQLite file. The calls are serialised.</summary>
public sealed class SqliteLibraryStore : ILibraryStore, IAsyncDisposable
{
    public const int SchemaVersion = 3;   // 2 added the shortcut; 3 stores MinimizeToTray

    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SQLiteAsyncConnection? _connection;

    public SqliteLibraryStore(string path) => _path = path;

    public Task<IReadOnlyList<Song>> GetSongsAsync(CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<Song>>(
            async db => await db.Table<Song>().OrderByDescending(s => s.MatchedAtUtc).ToListAsync(),
            cancellationToken);

    public Task<Song> SaveMatchAsync(RecognizedSong match, DateTime matchedAtUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(match);
        return RunAsync(
            async db =>
            {
                var song = Find(await db.Table<Song>().ToListAsync(), match) ?? new Song();
                song.TrackId = match.TrackId ?? song.TrackId;
                song.Title = match.Title;
                song.Artist = match.Artist;
                song.Album = match.Album;
                if (song.ArtworkUrl != match.ArtworkUrl) song.ArtworkFile = null;
                song.ArtworkUrl = match.ArtworkUrl;
                song.GoogleMid = match.GoogleMid;
                song.YoutubeId = match.YoutubeId;
                song.MatchedAtUtc = matchedAtUtc;

                if (song.Id == 0) await db.InsertAsync(song);
                else await db.UpdateAsync(song);
                return song;
            },
            cancellationToken);
    }

    public Task SetArtworkAsync(int songId, string artworkFile, CancellationToken cancellationToken) =>
        RunAsync(
            db => db.ExecuteAsync("UPDATE Songs SET ArtworkFile = ? WHERE Id = ?", artworkFile, songId),
            cancellationToken);

    public Task DeleteSongAsync(int songId, CancellationToken cancellationToken) =>
        RunAsync(db => db.DeleteAsync<Song>(songId), cancellationToken);

    public Task<AppSettings> GetSettingsAsync(CancellationToken cancellationToken) =>
        RunAsync(
            async db => await db.FindAsync<AppSettings>(AppSettings.RowId) ?? new AppSettings(),
            cancellationToken);

    public Task SaveSettingsAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Id = AppSettings.RowId;
        return RunAsync(db => db.InsertOrReplaceAsync(settings), cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null) await _connection.CloseAsync();
        _connection = null;
        _gate.Dispose();
    }

    // Same song: the same track ID. Without one on either side, the same artist and title.
    private static Song? Find(List<Song> songs, RecognizedSong match)
    {
        var byId = match.TrackId is { } id ? songs.Find(s => s.TrackId == id) : null;
        return byId ?? songs.Find(s =>
            (s.TrackId is null || match.TrackId is null)
            && string.Equals(s.Artist, match.Artist, StringComparison.OrdinalIgnoreCase)
            && string.Equals(s.Title, match.Title, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<T> RunAsync<T>(Func<SQLiteAsyncConnection, Task<T>> work, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await work(_connection ??= await OpenAsync());
        }
        finally
        {
            _gate.Release();
        }
    }

    // Version 2 stored the opposite, as KeepMinimizedOnTaskbar. A database from before that has neither
    // and gets the default. The old column is left behind, unused.
    private static async Task MigrateMinimizeToTrayAsync(SQLiteAsyncConnection db)
    {
        var columns = await db.GetTableInfoAsync("Settings");
        var value = columns.Exists(c => c.Name == "KeepMinimizedOnTaskbar")
            ? "COALESCE(KeepMinimizedOnTaskbar, 0) = 0"
            : "1";
        await db.ExecuteAsync($"UPDATE Settings SET MinimizeToTray = {value}");
    }

    private async Task<SQLiteAsyncConnection> OpenAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var db = new SQLiteAsyncConnection(_path);
        try
        {
            var version = await db.ExecuteScalarAsync<int>("PRAGMA user_version");
            if (version > SchemaVersion)
                throw new InvalidOperationException(
                    $"The database has schema {version}; this version of SongTile reads up to {SchemaVersion}.");

            await db.CreateTableAsync<Song>();
            await db.CreateTableAsync<AppSettings>();
            if (version < 3) await MigrateMinimizeToTrayAsync(db);
            await db.ExecuteAsync($"PRAGMA user_version = {SchemaVersion}");
            return db;
        }
        catch
        {
            await db.CloseAsync();
            throw;
        }
    }
}

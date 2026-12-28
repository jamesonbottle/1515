using System.Net;
using Serilog.Core;
using SongTile.Core.Library;
using SQLite;

namespace SongTile.Core.Tests;

[TestClass]
public sealed class LibraryTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly string[] NewestFirst = ["One", "Two"];
    private static CancellationToken None => CancellationToken.None;

    [TestMethod]
    public async Task RepeatMatchMovesToTheTop()
    {
        using var folder = new TempFolder();
        await using var store = new SqliteLibraryStore(folder.File("library.db"));

        await store.SaveMatchAsync(Samples.Song("One", trackId: 1), Start, None);
        await store.SaveMatchAsync(Samples.Song("Two", trackId: 2), Start.AddMinutes(1), None);
        await store.SaveMatchAsync(Samples.Song("One", trackId: 1), Start.AddMinutes(2), None);

        var songs = await store.GetSongsAsync(None);
        CollectionAssert.AreEqual(NewestFirst, songs.Select(s => s.Title).ToArray());
    }

    [TestMethod]
    public async Task FallsBackToArtistAndTitleWithoutATrackId()
    {
        using var folder = new TempFolder();
        await using var store = new SqliteLibraryStore(folder.File("library.db"));

        await store.SaveMatchAsync(Samples.Song("Song"), Start, None);
        await store.SaveMatchAsync(Samples.Song("SONG", trackId: 5), Start, None);
        Assert.HasCount(1, await store.GetSongsAsync(None));

        // Two different track IDs are two songs, even with the same name.
        await store.SaveMatchAsync(Samples.Song("Song", trackId: 6), Start, None);
        Assert.HasCount(2, await store.GetSongsAsync(None));
    }

    [TestMethod]
    public async Task DeletesSongsAndKeepsSettings()
    {
        using var folder = new TempFolder();
        var path = folder.File("library.db");
        await using (var store = new SqliteLibraryStore(path))
        {
            var song = await store.SaveMatchAsync(Samples.Song(), Start, None);
            await store.DeleteSongAsync(song.Id, None);
            Assert.IsEmpty(await store.GetSongsAsync(None));

            var settings = await store.GetSettingsAsync(None);
            Assert.IsTrue(settings.CloseToTray);
            Assert.IsTrue(settings.MinimizeToTray);
            Assert.IsFalse(settings.Autostart);
            settings.ApiKey = "test-key";
            settings.StartHidden = true;
            settings.MinimizeToTray = false;
            await store.SaveSettingsAsync(settings, None);
        }

        await using var reopened = new SqliteLibraryStore(path);
        var saved = await reopened.GetSettingsAsync(None);
        Assert.AreEqual("test-key", saved.ApiKey);
        Assert.IsTrue(saved.StartHidden);
        Assert.IsFalse(saved.MinimizeToTray);
    }

    [TestMethod]
    [DataRow(null, true)]
    [DataRow(0, true)]
    [DataRow(1, false)]
    public async Task MigratesTheMinimizeSetting(int? keptOnTaskbar, bool expected)
    {
        using var folder = new TempFolder();
        var path = folder.File("library.db");
        var db = new SQLiteAsyncConnection(path);
        var column = keptOnTaskbar is null ? "" : ", KeepMinimizedOnTaskbar integer";
        await db.ExecuteAsync($"CREATE TABLE Settings (Id integer primary key not null, ApiKey varchar{column})");
        await db.ExecuteAsync("INSERT INTO Settings (Id, ApiKey) VALUES (1, 'test-key')");
        if (keptOnTaskbar is { } kept) await db.ExecuteAsync("UPDATE Settings SET KeepMinimizedOnTaskbar = ?", kept);
        await db.ExecuteAsync("PRAGMA user_version = 2");
        await db.CloseAsync();

        await using var store = new SqliteLibraryStore(path);
        var settings = await store.GetSettingsAsync(None);

        Assert.AreEqual(expected, settings.MinimizeToTray);
        Assert.AreEqual("test-key", settings.ApiKey);
    }

    [TestMethod]
    public async Task RefusesANewerSchema()
    {
        using var folder = new TempFolder();
        var path = folder.File("library.db");
        var db = new SQLiteAsyncConnection(path);
        await db.ExecuteAsync($"PRAGMA user_version = {SqliteLibraryStore.SchemaVersion + 1}");
        await db.CloseAsync();

        await using var store = new SqliteLibraryStore(path);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => store.GetSongsAsync(None));
    }

    [TestMethod]
    public async Task ArtworkIsDownloadedOnce()
    {
        using var folder = new TempFolder();
        using var handler = new FakeHttp(() => new(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
        using var http = new HttpClient(handler);
        var cache = new ArtworkCache(http, folder.File("art"), Logger.None);

        var first = await cache.GetAsync("https://example.invalid/cover", None);
        var second = await cache.GetAsync("https://example.invalid/cover", None);

        Assert.AreEqual(first, second);
        Assert.IsTrue(File.Exists(first));
        Assert.AreEqual(1, handler.Calls);
    }

    [TestMethod]
    [DataRow(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, ".jpg")]
    [DataRow(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, ".png")]
    [DataRow(new byte[] { 0x47, 0x49, 0x46, 0x38 }, ".gif")]
    public async Task ArtworkIsNamedForItsFormat(byte[] bytes, string extension)
    {
        using var folder = new TempFolder();
        using var handler = new FakeHttp(() => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        using var http = new HttpClient(handler);
        var cache = new ArtworkCache(http, folder.File("art"), Logger.None);

        var first = await cache.GetAsync("https://example.invalid/cover", None);
        var second = await cache.GetAsync("https://example.invalid/cover", None);

        Assert.AreEqual(extension, Path.GetExtension(first));
        Assert.AreEqual(first, second);
        Assert.AreEqual(1, handler.Calls);
    }

    [TestMethod]
    public async Task MissingArtworkIsNull()
    {
        using var folder = new TempFolder();
        using var handler = new FakeHttp(() => new(HttpStatusCode.NotFound));
        using var http = new HttpClient(handler);
        var cache = new ArtworkCache(http, folder.File("art"), Logger.None);

        Assert.IsNull(await cache.GetAsync("https://example.invalid/cover", None));
        Assert.IsNull(await cache.GetAsync("file:///c:/secret", None));
        Assert.IsNull(await cache.GetAsync(null, None));
    }

    [TestMethod]
    public async Task ArtworkThatStallsIsGivenUp()
    {
        using var folder = new TempFolder();
        using var handler = new FakeHttp(() => new(HttpStatusCode.OK) { Content = new StalledContent() });
        using var http = new HttpClient(handler);
        var cache = new ArtworkCache(http, folder.File("art"), Logger.None) { DownloadTimeout = TimeSpan.FromMilliseconds(200) };

        var download = cache.GetAsync("https://example.invalid/cover", None);

        // Throws if it is still downloading.
        Assert.IsNull(await download.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public async Task OversizedArtworkStopsBeingReadAtTheLimit()
    {
        using var folder = new TempFolder();
        using var body = new UnsizedContent(megabytes: 50);
        using var handler = new FakeHttp(() => new(HttpStatusCode.OK) { Content = body });
        using var http = new HttpClient(handler);
        var cache = new ArtworkCache(http, folder.File("art"), Logger.None);

        Assert.IsNull(await cache.GetAsync("https://example.invalid/cover", None));
        Assert.IsLessThanOrEqualTo(10 * 1024 * 1024, body.Written);
    }

    [TestMethod]
    public void YouTubeLinkNeedsAnId()
    {
        Assert.IsNull(YouTubeLink.For(null));
        Assert.AreEqual("https://www.youtube.com/watch?v=abc", YouTubeLink.For("abc")!.AbsoluteUri);
    }
}

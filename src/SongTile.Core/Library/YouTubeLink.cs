namespace SongTile.Core.Library;

public static class YouTubeLink
{
    private const string WatchUrl = "https://www.youtube.com/watch?v=";

    /// <summary>Null when the match came without a YouTube video.</summary>
    public static Uri? For(string? youtubeId) =>
        string.IsNullOrWhiteSpace(youtubeId) ? null : new Uri(WatchUrl + Uri.EscapeDataString(youtubeId));
}

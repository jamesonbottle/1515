using SongTile.Core.Recognition;

namespace SongTile.Core.ViewModels;

public sealed class SongViewModel
{
    public SongViewModel(Song song)
    {
        Title = song.Title;
        Subtitle = string.Join(" · ", new[] { song.Artist, song.Album }.Where(s => s is not null));
        Link = new Uri(song.YouTubeId is { } id
            ? $"https://music.youtube.com/watch?v={Uri.EscapeDataString(id)}"
            : $"https://www.google.com/search?q={Uri.EscapeDataString($"{song.Title} {song.Artist}")}");
        ArtUri = Uri.TryCreate(song.ArtUrl, UriKind.Absolute, out var art) && art.Scheme == Uri.UriSchemeHttps
            ? art
            : null;
    }

    public string Title { get; }
    public string Subtitle { get; }
    public Uri Link { get; }
    public Uri? ArtUri { get; }
}

using System.Globalization;
using Microsoft.UI.Xaml.Media.Imaging;
using SongTile.Core.Library;

namespace SongTile.ViewModels;

public sealed partial class SongViewModel(Song song)
{
    public int Id => song.Id;

    public string Title => song.Title;

    public string Artist => song.Artist;

    public string Album => song.Album;

    public string? YoutubeId => song.YoutubeId;

    public string Date => song.MatchedAtUtc.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

    public BitmapImage? Artwork { get; } =
        song.ArtworkFile is { } file && File.Exists(file) ? new BitmapImage(new Uri(file)) : null;

    public string Description => string.Join(", ", new[] { Title, Artist, Album, Date }.Where(t => t.Length > 0));
}

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media.Imaging;
using SongTile.Core.Library;

namespace SongTile.ViewModels;

public sealed partial class SongViewModel : ObservableObject
{
    private const string Separator = " · ";

    private Song _song;
    private string? _artworkFile;
    private BitmapImage? _artwork;

    public SongViewModel(Song song, MainViewModel owner)
    {
        _song = song;
        Owner = owner;
        LoadArtwork();
    }

    /// <summary>Holds the commands that a row's links run.</summary>
    public MainViewModel Owner { get; }

    public int Id => _song.Id;

    public string Title => _song.Title;

    public string Artist => _song.Artist;

    public string Subtitle => string.Join(Separator, new[] { _song.Artist, _song.Album }.Where(t => t.Length > 0));

    public string? YoutubeId => _song.YoutubeId;

    public string Date => _song.MatchedAtUtc.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

    public BitmapImage? Artwork
    {
        get => _artwork;
        private set => SetProperty(ref _artwork, value);
    }

    public string Description =>
        string.Join(", ", new[] { Title, Artist, _song.Album, Date }.Where(t => t.Length > 0));

    /// <summary>Takes a newer copy of the same song, keeping its row.</summary>
    public void Update(Song song)
    {
        _song = song;
        LoadArtwork();
        OnPropertyChanged(string.Empty);   // any of the texts may differ
    }

    // A new image only for a new file, so an unchanged cover isn't decoded again.
    private void LoadArtwork()
    {
        var file = _song.ArtworkFile is { } path && File.Exists(path) ? path : null;
        if (file == _artworkFile) return;
        _artworkFile = file;
        Artwork = file is null ? null : new BitmapImage(new Uri(file));
    }
}

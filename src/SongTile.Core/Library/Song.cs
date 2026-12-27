using SQLite;

namespace SongTile.Core.Library;

[Table("Songs")]
public sealed class Song
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public long? TrackId { get; set; }

    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Album { get; set; } = "";
    public string? ArtworkUrl { get; set; }
    public string? ArtworkFile { get; set; }
    public string? GoogleMid { get; set; }
    public string? YoutubeId { get; set; }
    public DateTime MatchedAtUtc { get; set; }
}

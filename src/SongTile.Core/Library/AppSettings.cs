using SongTile.Core.Protocol;
using SQLite;

namespace SongTile.Core.Library;

/// <summary>The single settings row.</summary>
[Table("Settings")]
public sealed class AppSettings
{
    public const int RowId = 1;

    public const double DefaultOverlayOpacity = 0.7;
    public const double MinOverlayOpacity = 0.2;

    [PrimaryKey]
    public int Id { get; set; } = RowId;

    public bool CloseToTray { get; set; } = true;
    public bool StartHidden { get; set; }
    public bool Autostart { get; set; }

    /// <summary>Opacity of the "Searching" overlay's background; its text stays solid.</summary>
    public double OverlayOpacity { get; set; } = DefaultOverlayOpacity;

    public string ApiKey { get; set; } = "";
    public string AndroidPackage { get; set; } = ProtocolConstants.DefaultAndroidPackage;
    public string AndroidCert { get; set; } = "";

    [Ignore]
    public ApiCredentials Credentials => new(ApiKey, AndroidPackage, AndroidCert);
}

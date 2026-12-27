using SongTile.Core.Protocol;
using SQLite;

namespace SongTile.Core.Library;

/// <summary>The single settings row.</summary>
[Table("Settings")]
public sealed class AppSettings
{
    public const int RowId = 1;

    [PrimaryKey]
    public int Id { get; set; } = RowId;

    public bool CloseToTray { get; set; } = true;
    public bool StartHidden { get; set; }
    public bool Autostart { get; set; }

    public string ApiKey { get; set; } = "";
    public string AndroidPackage { get; set; } = ProtocolConstants.DefaultAndroidPackage;
    public string AndroidCert { get; set; } = "";

    [Ignore]
    public ApiCredentials Credentials => new(ApiKey, AndroidPackage, AndroidCert);
}

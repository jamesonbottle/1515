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

    // Stored the other way round, so that a database from before this setting gets the default: to the tray.
    public bool KeepMinimizedOnTaskbar { get; set; }

    [Ignore]
    public bool MinimizeToTray
    {
        get => !KeepMinimizedOnTaskbar;
        set => KeepMinimizedOnTaskbar = !value;
    }

    public bool StartHidden { get; set; }
    public bool Autostart { get; set; }

    /// <summary>Opacity of the "Searching" overlay's background; its text stays solid.</summary>
    public double OverlayOpacity { get; set; } = DefaultOverlayOpacity;

    // Zero, as in a database from before the shortcut could be changed, means the default.
    public int HotkeyModifiers { get; set; }
    public int HotkeyKey { get; set; }

    public string ApiKey { get; set; } = "";
    public string AndroidPackage { get; set; } = ProtocolConstants.DefaultAndroidPackage;
    public string AndroidCert { get; set; } = "";

    [Ignore]
    public Hotkey Hotkey
    {
        get
        {
            var stored = new Hotkey((Library.HotkeyModifiers)HotkeyModifiers, HotkeyKey);
            return stored.IsValid ? stored : Hotkey.Default;
        }
        set => (HotkeyModifiers, HotkeyKey) = ((int)value.Modifiers, value.Key);
    }

    [Ignore]
    public ApiCredentials Credentials => new(ApiKey, AndroidPackage, AndroidCert);
}

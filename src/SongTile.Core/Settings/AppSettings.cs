namespace SongTile.Core.Settings;

/// <summary>What the user enters. The key and certificate are deliberately empty by default.</summary>
public sealed record AppSettings(
    string ApiKey = "",
    string AndroidPackage = "com.google.android.googlequicksearchbox",
    string AndroidCert = "",
    string Language = "en-US",
    string Country = "US",
    bool UsePcAudio = false,
    double OverlayOpacity = AppSettings.DefaultOverlayOpacity)
{
    public const double DefaultOverlayOpacity = 0.7;
    public const double MinOverlayOpacity = 0.2;
}

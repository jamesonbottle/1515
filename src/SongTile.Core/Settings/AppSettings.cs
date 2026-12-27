namespace SongTile.Core.Settings;

/// <summary>What the user enters. The key and certificate are deliberately empty by default.</summary>
public sealed record AppSettings(
    string ApiKey = "",
    string AndroidPackage = "com.google.android.googlequicksearchbox",
    string AndroidCert = "",
    string Language = "en-US",
    string Country = "US");

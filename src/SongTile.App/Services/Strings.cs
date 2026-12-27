using Microsoft.Windows.ApplicationModel.Resources;

namespace SongTile.Services;

/// <summary>User-facing text from Strings/*/Resources.resw.</summary>
public static class Strings
{
    private static readonly ResourceLoader Loader = new();

    public static string Get(string name) => Loader.GetString(name);
}

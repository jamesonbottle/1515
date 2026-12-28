using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Microsoft.Windows.ApplicationModel.Resources;

namespace SongTile.Services;

/// <summary>User-facing text from Strings/*/Resources.resw.</summary>
public static class Strings
{
    private static readonly ResourceLoader Loader = new();

    private static readonly ConcurrentDictionary<string, CompositeFormat> Templates = new();

    public static string Get(string name) => Loader.GetString(name);

    /// <summary>Fills in a text that has placeholders.</summary>
    public static string Format(string name, string value) => string.Format(
        CultureInfo.CurrentCulture, Templates.GetOrAdd(name, n => CompositeFormat.Parse(Get(n))), value);
}

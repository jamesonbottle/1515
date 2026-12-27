using System.Text.RegularExpressions;

namespace SongTile.Core.Settings;

public static partial class SettingsValidator
{
    /// <summary>Tidies pasted values, for example a certificate written as AA:BB:CC.</summary>
    public static AppSettings Normalize(AppSettings settings)
    {
        var language = (settings.Language ?? "").Trim().Split('-', 2);
        return settings with
        {
            ApiKey = (settings.ApiKey ?? "").Trim(),
            AndroidPackage = (settings.AndroidPackage ?? "").Trim(),
            AndroidCert = (settings.AndroidCert ?? "").Replace(":", "").Replace(" ", "").Trim().ToUpperInvariant(),
            Language = language.Length == 2
                ? $"{language[0].ToLowerInvariant()}-{language[1].ToUpperInvariant()}"
                : language[0].ToLowerInvariant(),
            Country = (settings.Country ?? "").Trim().ToUpperInvariant(),
            OverlayOpacity = double.IsFinite(settings.OverlayOpacity)
                ? Math.Clamp(settings.OverlayOpacity, AppSettings.MinOverlayOpacity, 1)
                : AppSettings.DefaultOverlayOpacity,
        };
    }

    /// <summary>Returns one message per problem. An empty list means the settings are usable.</summary>
    public static IReadOnlyList<string> Validate(AppSettings settings)
    {
        var value = Normalize(settings);
        var errors = new List<string>();

        if (value.ApiKey.Length == 0) errors.Add("Enter the API key.");
        else if (value.ApiKey.Any(c => c is <= ' ' or > '~')) errors.Add("The API key has spaces or odd characters.");

        if (!PackagePattern().IsMatch(value.AndroidPackage)) errors.Add("Enter a package name like com.example.app.");
        if (!CertPattern().IsMatch(value.AndroidCert)) errors.Add("The certificate SHA-1 must be 40 hex characters.");
        if (!LanguagePattern().IsMatch(value.Language)) errors.Add("Enter a language like en-US.");
        if (!CountryPattern().IsMatch(value.Country)) errors.Add("Enter a two-letter country like US.");
        return errors;
    }

    [GeneratedRegex(@"^[A-Za-z]\w*(\.[A-Za-z]\w*)+\z")]
    private static partial Regex PackagePattern();

    [GeneratedRegex(@"^[0-9A-F]{40}\z")]
    private static partial Regex CertPattern();

    [GeneratedRegex(@"^[a-z]{2,3}(-[A-Z]{2})?\z")]
    private static partial Regex LanguagePattern();

    [GeneratedRegex(@"^[A-Z]{2}\z")]
    private static partial Regex CountryPattern();
}

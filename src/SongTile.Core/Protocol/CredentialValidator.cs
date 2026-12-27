using System.Text.RegularExpressions;

namespace SongTile.Core.Protocol;

public static partial class CredentialValidator
{
    /// <summary>Tidies pasted values, for example a certificate written as AA:BB:CC.</summary>
    public static ApiCredentials Normalize(ApiCredentials value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(
            value.ApiKey.Trim(),
            value.AndroidPackage.Trim(),
            value.AndroidCert.Replace(":", "", StringComparison.Ordinal)
                .Replace(" ", "", StringComparison.Ordinal)
                .Trim()
                .ToUpperInvariant());
    }

    /// <summary>One entry per unusable field. Empty means the values can be sent.</summary>
    public static IReadOnlyList<CredentialProblem> Validate(ApiCredentials value)
    {
        var tidy = Normalize(value);
        var problems = new List<CredentialProblem>();
        if (!KeyPattern().IsMatch(tidy.ApiKey)) problems.Add(CredentialProblem.ApiKey);
        if (!PackagePattern().IsMatch(tidy.AndroidPackage)) problems.Add(CredentialProblem.AndroidPackage);
        if (!CertPattern().IsMatch(tidy.AndroidCert)) problems.Add(CredentialProblem.AndroidCert);
        return problems;
    }

    [GeneratedRegex(@"^[!-~]+\z")]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"^[A-Za-z]\w*(\.[A-Za-z]\w*)+\z")]
    private static partial Regex PackagePattern();

    [GeneratedRegex(@"^[0-9A-F]{40}\z")]
    private static partial Regex CertPattern();
}

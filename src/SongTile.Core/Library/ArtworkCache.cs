using System.Security.Cryptography;
using System.Text;

namespace SongTile.Core.Library;

public interface IArtworkCache
{
    /// <summary>Returns the local file for a cover, or null when it can't be had.</summary>
    Task<string?> GetAsync(string? url, CancellationToken cancellationToken);
}

public sealed class ArtworkCache(HttpClient http, string folder) : IArtworkCache
{
    private const long MaxBytes = 10 * 1024 * 1024;
    private const string UnknownExtension = ".img";

    // Windows notifications only take these, and go by the file's extension.
    private static readonly string[] ImageExtensions = [".jpg", ".png", ".gif"];

    public async Task<string?> GetAsync(string? url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return null;

        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)));
        var path = Path.Combine(folder, name);
        if (ImageExtensions.Select(e => path + e).FirstOrDefault(File.Exists) is { } cached) return cached;

        // Reuse another format too. An .img that is really a JPEG, PNG or GIF was saved by an older version.
        var unknown = path + UnknownExtension;
        if (File.Exists(unknown) && ExtensionFor(await File.ReadAllBytesAsync(unknown, cancellationToken)) == UnknownExtension)
            return unknown;

        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes) return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.LongLength is 0 or > MaxBytes) return null;

            Directory.CreateDirectory(folder);
            var file = path + ExtensionFor(bytes);
            var temporary = file + ".tmp";
            await File.WriteAllBytesAsync(temporary, bytes, cancellationToken);
            File.Move(temporary, file, overwrite: true);
            return file;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A missing cover is shown as a placeholder, whatever the reason.
            Serilog.Log.Warning(ex, "Couldn't fetch artwork");
            return null;
        }
    }

    private static string ExtensionFor(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? ".jpg"
        : bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? ".png"
        : bytes.StartsWith("GIF8"u8) ? ".gif"
        : UnknownExtension;
}

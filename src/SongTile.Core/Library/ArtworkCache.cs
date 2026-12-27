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
    private const string Extension = ".img";

    public async Task<string?> GetAsync(string? url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return null;

        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)));
        var file = Path.Combine(folder, name + Extension);
        if (File.Exists(file)) return file;

        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes) return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.LongLength is 0 or > MaxBytes) return null;

            Directory.CreateDirectory(folder);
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
}

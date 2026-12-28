using System.Security.Cryptography;
using System.Text;
using Serilog;

namespace SongTile.Core.Library;

public interface IArtworkCache
{
    /// <summary>Returns the local file for a cover, or null when it can't be had.</summary>
    Task<string?> GetAsync(string? url, CancellationToken cancellationToken);
}

public sealed class ArtworkCache(HttpClient http, string folder, ILogger log) : IArtworkCache
{
    private const long MaxBytes = 10 * 1024 * 1024;
    private const string UnknownExtension = ".img";

    // Windows notifications only take these, and go by the file's extension.
    private static readonly string[] ImageExtensions = [".jpg", ".png", ".gif"];

    /// <summary>How long a cover may take, headers and body together.</summary>
    public TimeSpan DownloadTimeout { get; init; } = TimeSpan.FromSeconds(30);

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
            // HttpClient's and the resilience handler's timeouts end when the headers arrive, so the
            // deadline for the whole download is set here.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(DownloadTimeout);

            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode) return null;

            // Stops reading at the limit, whether or not the server says how long the body is.
            await response.Content.LoadIntoBufferAsync(MaxBytes, deadline.Token);
            var bytes = await response.Content.ReadAsByteArrayAsync(deadline.Token);
            if (bytes.Length == 0) return null;

            Directory.CreateDirectory(folder);
            var file = path + ExtensionFor(bytes);
            var temporary = file + ".tmp";
            await File.WriteAllBytesAsync(temporary, bytes, deadline.Token);
            File.Move(temporary, file, overwrite: true);
            return file;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A missing cover is shown as a placeholder, whatever the reason.
            log.Warning(ex, "Couldn't fetch artwork");
            return null;
        }
    }

    private static string ExtensionFor(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? ".jpg"
        : bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? ".png"
        : bytes.StartsWith("GIF8"u8) ? ".gif"
        : UnknownExtension;
}

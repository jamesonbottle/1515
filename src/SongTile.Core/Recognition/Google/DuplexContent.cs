using System.Net;
using System.Net.Http.Headers;

namespace SongTile.Core.Recognition.Google;

/// <summary>A request body of unknown length that is written while the response arrives.</summary>
internal sealed class DuplexContent : HttpContent
{
    private readonly Func<Stream, Task> _write;

    public DuplexContent(string mediaType, Func<Stream, Task> write)
    {
        _write = write;
        Headers.ContentType = new MediaTypeHeaderValue(mediaType);
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => _write(stream);

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}

using System.Buffers.Binary;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SongTile.Core.Recognition.Google;
using static SongTile.Core.Recognition.Google.ProtoWriter;

namespace SongTile.Core.Tests;

internal enum ServerBehaviour
{
    MatchAfterThreeChunks,
    NoMatchAtEndOfAudio,
    RejectKey,
}

/// <summary>A local gRPC server (HTTP/2 without TLS) that acts like the song search service.</summary>
internal sealed class FakeSoundSearchServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FakeSoundSearchServer(WebApplication app, Uri endpoint) => (_app, Endpoint) = (app, endpoint);

    public Uri Endpoint { get; }

    public static async Task<FakeSoundSearchServer> StartAsync(ServerBehaviour behaviour)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(
            System.Net.IPAddress.Loopback, 0, o => o.Protocols = HttpProtocols.Http2));

        var app = builder.Build();
        app.MapPost("/search", context => HandleAsync(context, behaviour));
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new FakeSoundSearchServer(app, new Uri(address + "/search"));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static async Task HandleAsync(HttpContext context, ServerBehaviour behaviour)
    {
        var response = context.Response;
        response.ContentType = "application/grpc";
        if (behaviour == ServerBehaviour.RejectKey)
        {
            response.Headers["grpc-status"] = "7";
            response.Headers["grpc-message"] = "PERMISSION%20DENIED";
            return;
        }

        try
        {
            var count = 0;
            var endOfAudio = SoundSearchMessages.EndOfAudio();
            await foreach (var message in GrpcFraming.ReadAsync(context.Request.Body, context.RequestAborted))
            {
                if (message.SequenceEqual(endOfAudio)) break;
                if (++count == 4 && behaviour == ServerBehaviour.MatchAfterThreeChunks)
                {
                    var match = Message(1, Message(3, Text(1, "Artist"), Text(2, "Title")));
                    await WriteAsync(response, Message(35351945, Message(1, match)));
                    return;
                }
            }
            await WriteAsync(response, Message(35351945, Message(1, Number(2, 1))));
        }
        catch (Exception) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client hung up after getting its answer.
        }
        catch (IOException) { }
    }

    private static async Task WriteAsync(HttpResponse response, byte[] message)
    {
        var frame = new byte[5 + message.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), message.Length);
        message.CopyTo(frame, 5);
        await response.Body.WriteAsync(frame);
        await response.Body.FlushAsync();
    }
}

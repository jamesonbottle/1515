using System.Runtime.CompilerServices;
using SongTile.Core.Recognition;
using SongTile.Core.Recognition.Google;

namespace SongTile.Core.Tests;

public class GoogleSoundSearchClientTests
{
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds(30);
    private int _released;

    [Fact]
    public async Task Stops_recording_as_soon_as_a_song_is_found()
    {
        await using var server = await FakeSoundSearchServer.StartAsync(ServerBehaviour.MatchAfterThreeChunks);

        var songs = await Client(server).RecognizeAsync(Microphone, Sample.Settings, default).WaitAsync(Guard);

        Assert.Equal("Title", Assert.Single(songs).Title);
        Assert.Equal(1, _released);
    }

    [Fact]
    public async Task Returns_no_match_when_the_listening_time_runs_out()
    {
        await using var server = await FakeSoundSearchServer.StartAsync(ServerBehaviour.NoMatchAtEndOfAudio);

        var songs = await Client(server, listenSeconds: 1)
            .RecognizeAsync(Microphone, Sample.Settings, default).WaitAsync(Guard);

        Assert.Empty(songs);
        Assert.Equal(1, _released);
    }

    [Fact]
    public async Task Explains_rejected_settings()
    {
        await using var server = await FakeSoundSearchServer.StartAsync(ServerBehaviour.RejectKey);

        var error = await Assert.ThrowsAsync<RecognitionException>(
            () => Client(server).RecognizeAsync(Microphone, Sample.Settings, default).WaitAsync(Guard));

        Assert.Contains("rejected", error.Message);
    }

    [Fact]
    public async Task Surfaces_microphone_errors_unchanged()
    {
        await using var server = await FakeSoundSearchServer.StartAsync(ServerBehaviour.NoMatchAtEndOfAudio);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Client(server).RecognizeAsync(BlockedMicrophone, Sample.Settings, default).WaitAsync(Guard));
    }

    [Fact]
    public async Task Can_be_cancelled()
    {
        await using var server = await FakeSoundSearchServer.StartAsync(ServerBehaviour.NoMatchAtEndOfAudio);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Client(server).RecognizeAsync(Microphone, Sample.Settings, cancel.Token).WaitAsync(Guard));

        Assert.Equal(1, _released);
    }

    // The real service can answer and close the stream while audio is still being sent.
    [Fact]
    public async Task Keeps_the_answer_when_the_server_stops_accepting_audio()
    {
        var match = ProtoWriter.Message(1, ProtoWriter.Message(3, ProtoWriter.Text(2, "Title")));
        var client = new GoogleSoundSearchClient(new HttpClient(new HangsUpHandler(
            ProtoWriter.Message(35351945, ProtoWriter.Message(1, match)))));

        var songs = await client.RecognizeAsync(Microphone, Sample.Settings, default).WaitAsync(Guard);

        Assert.Equal("Title", Assert.Single(songs).Title);
    }

    private static GoogleSoundSearchClient Client(FakeSoundSearchServer server, int listenSeconds = 10) => new(
        new HttpClient(),
        new GoogleSoundSearchOptions
        {
            Endpoint = server.Endpoint,
            ListenDuration = TimeSpan.FromSeconds(listenSeconds),
        });

    private async IAsyncEnumerable<byte[]> Microphone([EnumeratorCancellation] CancellationToken token)
    {
        try
        {
            while (true)
            {
                await Task.Delay(50, token);
                yield return [1, 2, 3];
            }
        }
        finally
        {
            _released++;
        }
    }

    private static async IAsyncEnumerable<byte[]> BlockedMicrophone([EnumeratorCancellation] CancellationToken token)
    {
        await Task.Yield();
        if (!token.IsCancellationRequested) throw new UnauthorizedAccessException("blocked");
        yield break;
    }

    /// <summary>Fails every upload write the way HttpClient does once the server has closed the stream.</summary>
    private sealed class HangsUpHandler(byte[] message) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await request.Content!.CopyToAsync(new ClosedStream(), cancellationToken);
            var frame = new byte[5 + message.Length];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), message.Length);
            message.CopyTo(frame, 5);
            return new HttpResponseMessage { Content = new ByteArrayContent(frame) };
        }
    }

    private sealed class ClosedStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
            throw new TaskCanceledException();

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            throw new TaskCanceledException();
    }
}

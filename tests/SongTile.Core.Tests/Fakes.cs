using System.Net;
using Grpc.Core;
using Serilog.Core;
using Serilog.Events;
using SongTile.Core.Audio;
using SongTile.Core.Library;
using SongTile.Core.Protocol;
using Proto = Speech.S3;

[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]

namespace SongTile.Core.Tests;

internal static class Samples
{
    public static readonly ApiCredentials Credentials = new("test-key", "com.example.app", new string('A', 40));

    public static RecognizedSong Song(string title = "Title", string artist = "Artist", long? trackId = null) =>
        new(title, artist, "Album", null, trackId, null, null);

    public static Proto.Response Match(params Proto.Song[] songs)
    {
        var matches = new Proto.Matches();
        matches.Songs.AddRange(songs);
        return new() { Result = new Proto.Result { Matches = matches } };
    }

    public static Proto.Song ProtoSong(string title) => new()
    {
        Score = 1,
        Metadata = new Proto.Metadata { Title = title, Artist = "Artist", Album = "Album", TrackId = 7, YoutubeId = "abc" },
    };

    public static async IAsyncEnumerable<byte[]> Audio(int chunks)
    {
        for (var i = 0; i < chunks; i++)
        {
            await Task.Yield();
            yield return [1, 2, 3];
        }
    }
}

/// <summary>A temporary folder that is removed afterwards.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("songtile").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    // Fails the test if something still holds a file open.
    public void Dispose() => Directory.Delete(Path, recursive: true);
}

/// <summary>Stands in for Google, so tests never leave the machine.</summary>
internal sealed class FakeService : CallInvoker
{
    private readonly TaskCompletionSource _inputEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<Proto.Request> Requests { get; } = [];

    public Metadata? Headers { get; private set; }

    public List<Proto.Response> Responses { get; } = [];

    public Exception? Failure { get; init; }

    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options)
    {
        Headers = options.Headers;
        return new(
            (IClientStreamWriter<TRequest>)(object)new Writer(this),
            (IAsyncStreamReader<TResponse>)(object)new Reader(this),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => [],
            () => { });
    }

    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
        throw new NotSupportedException();

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
        throw new NotSupportedException();

    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
        throw new NotSupportedException();

    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options) =>
        throw new NotSupportedException();

    private sealed class Writer(FakeService service) : IClientStreamWriter<Proto.Request>
    {
        public WriteOptions? WriteOptions { get; set; }

        public Task WriteAsync(Proto.Request message)
        {
            service.Requests.Add(message);
            return Task.CompletedTask;
        }

        public Task CompleteAsync()
        {
            service._inputEnded.TrySetResult();
            return Task.CompletedTask;
        }
    }

    // Answers once all the audio has arrived.
    private sealed class Reader(FakeService service) : IAsyncStreamReader<Proto.Response>
    {
        private int _next = -1;

        public Proto.Response Current => service.Responses[_next];

        public async Task<bool> MoveNext(CancellationToken cancellationToken)
        {
            if (service.Failure is { } failure) throw failure;
            await service._inputEnded.Task.WaitAsync(cancellationToken);
            return ++_next < service.Responses.Count;
        }
    }
}

/// <summary>Silence until the stop token fires, like a loopback capture.</summary>
internal sealed class FakePcmSource(Exception? failure = null) : IPcmSource
{
    public int Opens { get; private set; }

    public IPcmReader Open(CancellationToken stopToken)
    {
        Opens++;
        return failure is null ? new Reader(stopToken) : throw failure;
    }

    private sealed class Reader(CancellationToken stop) : IPcmReader
    {
        public int Read(byte[] buffer)
        {
            if (stop.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(5))) return 0;
            Array.Clear(buffer);
            return buffer.Length;
        }

        public void Dispose()
        {
        }
    }
}

internal sealed class FakeRecognizer(Func<Action, CancellationToken, Task<RecognizedSong?>> answer) : IMusicRecognizer
{
    public Task<RecognizedSong?> RecognizeAsync(
        IAsyncEnumerable<byte[]> audio,
        ApiCredentials credentials,
        Action audioSent,
        CancellationToken cancellationToken) => answer(audioSent, cancellationToken);
}

internal sealed class NoCue : ISearchCue
{
    public Task PlayAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>A start sound that lasts until the test says so.</summary>
internal sealed class SlowCue : ISearchCue
{
    public TaskCompletionSource Playing { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>As when a cancel comes too late for the sound to notice.</summary>
    public bool IgnoresCancellation { get; init; }

    public Task PlayAsync(CancellationToken cancellationToken)
    {
        Playing.TrySetResult();
        return IgnoresCancellation ? Done.Task : Done.Task.WaitAsync(cancellationToken);
    }
}

internal sealed class NoArtwork : IArtworkCache
{
    public Task<string?> GetAsync(string? url, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}

/// <summary>A cover that arrives when the test says so.</summary>
internal sealed class SlowArtwork : IArtworkCache
{
    public TaskCompletionSource<string?> File { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<string?> GetAsync(string? url, CancellationToken cancellationToken) => File.Task;
}

internal sealed class FakeHttp(Func<HttpResponseMessage> respond) : HttpMessageHandler
{
    public int Calls { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(respond());
    }
}

/// <summary>A response body that never arrives, after the headers have.</summary>
internal sealed class StalledContent : HttpContent
{
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override Task SerializeToStreamAsync(
        Stream stream, TransportContext? context, CancellationToken cancellationToken) =>
        Task.Delay(Timeout.Infinite, cancellationToken);

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}

/// <summary>A large body of unstated length, counting how much of it was taken.</summary>
internal sealed class UnsizedContent(int megabytes) : HttpContent
{
    public long Written { get; private set; }

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        var block = new byte[1024 * 1024];
        for (var i = 0; i < megabytes; i++)
        {
            await stream.WriteAsync(block);
            Written += block.Length;
        }
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}

/// <summary>A store whose saving of a match waits until the test says so.</summary>
internal sealed class SlowStore(ILibraryStore inner) : ILibraryStore
{
    public TaskCompletionSource Saving { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<Song> SaveMatchAsync(
        RecognizedSong match, DateTime matchedAtUtc, CancellationToken cancellationToken)
    {
        Saving.TrySetResult();
        await Release.Task;
        return await inner.SaveMatchAsync(match, matchedAtUtc, cancellationToken);
    }

    public Task<IReadOnlyList<Song>> GetSongsAsync(CancellationToken cancellationToken) =>
        inner.GetSongsAsync(cancellationToken);

    public Task SetArtworkAsync(int songId, string artworkFile, CancellationToken cancellationToken) =>
        inner.SetArtworkAsync(songId, artworkFile, cancellationToken);

    public Task DeleteSongAsync(int songId, CancellationToken cancellationToken) =>
        inner.DeleteSongAsync(songId, cancellationToken);

    public Task<AppSettings> GetSettingsAsync(CancellationToken cancellationToken) =>
        inner.GetSettingsAsync(cancellationToken);

    public Task SaveSettingsAsync(AppSettings settings, CancellationToken cancellationToken) =>
        inner.SaveSettingsAsync(settings, cancellationToken);
}

/// <summary>Keeps what was logged.</summary>
internal sealed class LogRecorder : ILogEventSink
{
    public List<LogEvent> Events { get; } = [];

    public void Emit(LogEvent logEvent) => Events.Add(logEvent);
}

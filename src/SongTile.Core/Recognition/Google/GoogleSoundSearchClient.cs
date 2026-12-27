using System.Net;
using System.Net.Http.Headers;
using System.Runtime.ExceptionServices;
using SongTile.Core.Settings;

namespace SongTile.Core.Recognition.Google;

/// <summary>
/// Client for the streaming service behind the Google app's song search. The service is
/// undocumented and can change without notice. Protocol notes:
/// https://github.com/autowert66/gle-soundsearch/blob/main/PROTOCOL.md
/// </summary>
public sealed class GoogleSoundSearchClient(HttpClient http, GoogleSoundSearchOptions? options = null)
    : ISongRecognizer
{
    private readonly GoogleSoundSearchOptions _options = options ?? new();

    public async Task<IReadOnlyList<Song>> RecognizeAsync(
        Func<CancellationToken, IAsyncEnumerable<byte[]>> audio,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        // "done" ends the whole exchange; "listen" only ends the recording.
        using var done = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var listen = CancellationTokenSource.CreateLinkedTokenSource(done.Token);
        done.CancelAfter(_options.ListenDuration + _options.ResponseTimeout);

        Exception? audioError = null;
        var upload = Task.CompletedTask;

        // gRPC bidirectional streaming: this runs while the response is being read.
        async Task UploadAsync(Stream body)
        {
            try
            {
                var header = SoundSearchMessages.Header(settings.Language, settings.Country);
                await GrpcFraming.WriteAsync(body, header, done.Token);
                listen.CancelAfter(_options.ListenDuration);

                await using var chunks = audio(listen.Token).GetAsyncEnumerator(listen.Token);
                while (!listen.IsCancellationRequested)
                {
                    // Only a failure to *record* is the caller's problem, so it is caught on its own.
                    try
                    {
                        if (!await chunks.MoveNextAsync()) break;
                    }
                    catch (OperationCanceledException) when (listen.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)   // for example: no microphone, or access denied
                    {
                        audioError = ex;
                        await done.CancelAsync();
                        return;
                    }
                    await GrpcFraming.WriteAsync(body, SoundSearchMessages.Audio(chunks.Current), done.Token);
                }

                done.Token.ThrowIfCancellationRequested();
                await GrpcFraming.WriteAsync(body, SoundSearchMessages.EndOfAudio(), done.Token);
            }
            catch (Exception)
            {
                // Writing failed: the request was cancelled, or the server has answered and
                // closed the stream. Either way, reading the response gives the real outcome.
            }
        }

        using var request = CreateRequest(settings, body => upload = UploadAsync(body));
        try
        {
            using var response = await http.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, done.Token);
            var songs = await ReadSongsAsync(response, done.Token);
            if (audioError is not null) ExceptionDispatchInfo.Throw(audioError);
            return songs;
        }
        catch (Exception) when (audioError is not null)
        {
            ExceptionDispatchInfo.Throw(audioError);
            throw;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("Google didn't answer in time.");
        }
        finally
        {
            await done.CancelAsync();
            await upload;   // the microphone is released before this method returns
        }
    }

    private HttpRequestMessage CreateRequest(AppSettings settings, Func<Stream, Task> upload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = new DuplexContent("application/grpc", upload),
        };
        request.Headers.TryAddWithoutValidation("te", "trailers");
        request.Headers.TryAddWithoutValidation("grpc-accept-encoding", "gzip");
        request.Headers.TryAddWithoutValidation("x-goog-api-key", settings.ApiKey);
        request.Headers.TryAddWithoutValidation("x-android-package", settings.AndroidPackage);
        request.Headers.TryAddWithoutValidation("x-android-cert", settings.AndroidCert);
        return request;
    }

    private static async Task<IReadOnlyList<Song>> ReadSongsAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
            throw new RecognitionException(
                $"Google returned HTTP {(int)response.StatusCode}. Check the values in Settings.");

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        await foreach (var message in GrpcFraming.ReadAsync(body, cancellationToken))
        {
            var reply = SoundSearchMessages.Parse(message);
            if (reply.ErrorCode is { } code)
                throw new RecognitionException($"Google couldn't process the audio (error {code}).");
            if (reply.Songs.Count > 0) return reply.Songs;
            if (reply.IsFinal) return [];
        }

        ThrowIfFailed(response);
        return [];
    }

    // gRPC reports status in the trailers, or in the headers when there is no body.
    private static void ThrowIfFailed(HttpResponseMessage response)
    {
        static string? Get(HttpHeaders headers, string name) =>
            headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;

        string? Find(string name) => Get(response.TrailingHeaders, name) ?? Get(response.Headers, name);

        var status = Find("grpc-status");
        if (status is null or "0") return;

        var detail = Uri.UnescapeDataString(Find("grpc-message") ?? "");
        throw new RecognitionException(status is "3" or "7" or "16"
            ? $"Google rejected the values in Settings. {detail}"
            : $"Google returned gRPC status {status}. {detail}");
    }
}

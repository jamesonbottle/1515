using System.Runtime.ExceptionServices;
using Google.Protobuf;
using Grpc.Core;
using Proto = Speech.S3;

namespace SongTile.Core.Protocol;

public sealed class S3Recognizer(Proto.S3StubbyClientConnectorService.S3StubbyClientConnectorServiceClient client)
    : IMusicRecognizer
{
    public async Task<RecognizedSong?> RecognizeAsync(
        IAsyncEnumerable<byte[]> audio,
        ApiCredentials credentials,
        Action audioSent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(audioSent);

        var headers = new Metadata
        {
            { ProtocolConstants.ApiKeyHeader, credentials.ApiKey },
            { ProtocolConstants.AndroidPackageHeader, credentials.AndroidPackage },
            { ProtocolConstants.AndroidCertHeader, credentials.AndroidCert },
        };

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var call = client.S3Bidi(headers, cancellationToken: stop.Token);
        Exception? audioFailure = null;
        var upload = UploadAsync(call.RequestStream, audio, audioSent, stop, ex => audioFailure = ex);
        try
        {
            while (await call.ResponseStream.MoveNext(stop.Token))
            {
                if (S3Messages.TryRead(call.ResponseStream.Current, out var song)) return song;
            }
            ThrowIfAudioFailed();
            return null;
        }
        catch (Exception ex) when (ex is RpcException or OperationCanceledException or InvalidProtocolBufferException)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A failure on the sending side cancels the call; report that failure, not the cancellation.
            ThrowIfAudioFailed();
            throw Translate(ex);
        }
        finally
        {
            await stop.CancelAsync();
            await upload;
        }

        void ThrowIfAudioFailed()
        {
            if (audioFailure is not null) ExceptionDispatchInfo.Throw(audioFailure);
        }
    }

    private static async Task UploadAsync(
        IClientStreamWriter<Proto.Request> requests,
        IAsyncEnumerable<byte[]> audio,
        Action audioSent,
        CancellationTokenSource stop,
        Action<Exception> failed)
    {
        try
        {
            if (!await TryWriteAsync(requests, S3Messages.Header())) return;

            // Exceptions from the audio itself are not caught here: they are the caller's problem.
            await foreach (var chunk in audio.WithCancellation(stop.Token))
            {
                if (!await TryWriteAsync(requests, S3Messages.Audio(chunk))) return;
            }

            if (!await TryWriteAsync(requests, S3Messages.End())) return;
            await requests.CompleteAsync();
            audioSent();
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            failed(ex);
            await stop.CancelAsync();
        }
    }

    // A failed write means the call is over; reading the response gives the reason.
    private static async Task<bool> TryWriteAsync(IClientStreamWriter<Proto.Request> requests, Proto.Request message)
    {
        try
        {
            await requests.WriteAsync(message);
            return true;
        }
        catch (Exception ex) when (ex is RpcException or InvalidOperationException or OperationCanceledException or IOException)
        {
            return false;
        }
    }

    private static RecognitionException Translate(Exception exception)
    {
        var error = exception switch
        {
            InvalidProtocolBufferException => RecognitionError.ChangedResponse,
            RpcException rpc => rpc.StatusCode switch
            {
                StatusCode.Unavailable => RecognitionError.NoNetwork,
                StatusCode.DeadlineExceeded => RecognitionError.Timeout,
                StatusCode.PermissionDenied or StatusCode.Unauthenticated or StatusCode.InvalidArgument
                    => RecognitionError.Rejected,
                StatusCode.Unimplemented => RecognitionError.ChangedResponse,
                StatusCode.Internal when rpc.Status.DebugException is InvalidProtocolBufferException
                    => RecognitionError.ChangedResponse,
                _ => RecognitionError.Failed,
            },
            _ => RecognitionError.Failed,
        };

        // The message carries no server detail: it could echo a header value into the log.
        var code = exception is RpcException status ? $" ({status.StatusCode})" : "";
        return new RecognitionException(error, $"Recognition failed: {error}{code}.");
    }
}

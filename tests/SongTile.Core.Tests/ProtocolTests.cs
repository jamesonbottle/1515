using System.Text.RegularExpressions;
using Google.Protobuf;
using Grpc.Core;
using SongTile.Core.Protocol;
using Proto = Speech.S3;

namespace SongTile.Core.Tests;

[TestClass]
public sealed partial class ProtocolTests
{
    [TestMethod]
    public void HeaderMatchesTheDumpInTheProtocolNotes()
    {
        var notes = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "protocol.md"));
        var dump = Convert.FromHexString(string.Concat(
            DumpLine().Matches(notes).Select(line => line.Groups[1].Value.Replace(" ", "", StringComparison.Ordinal))));

        Assert.HasCount(79, dump);
        CollectionAssert.AreEqual(dump, S3Messages.Header().ToByteArray());
    }

    [TestMethod]
    public void MatchReturnsTheFirstSong()
    {
        var response = Samples.Match(Samples.ProtoSong("First"), Samples.ProtoSong("Second"));

        Assert.IsTrue(S3Messages.TryRead(Proto.Response.Parser.ParseFrom(response.ToByteArray()), out var song));
        Assert.AreEqual("First", song!.Title);
        Assert.AreEqual(7L, song.TrackId);
        Assert.AreEqual("abc", song.YoutubeId);
        Assert.IsNull(song.ArtworkUrl);
    }

    [TestMethod]
    public void NoMatchSettlesWithoutASong()
    {
        var response = new Proto.Response { Result = new Proto.Result { Matches = new Proto.Matches { NoMatch = 1 } } };

        Assert.IsTrue(S3Messages.TryRead(response, out var song));
        Assert.IsNull(song);
    }

    [TestMethod]
    public void InterimResponseDoesNotSettle() =>
        Assert.IsFalse(S3Messages.TryRead(new Proto.Response { Done = 0 }, out _));

    [TestMethod]
    public void ErrorResponseIsRejected()
    {
        var response = new Proto.Response
        {
            Status = 2,
            ErrorCode = 13,
            Error = new Proto.Error { Code = 13, Text = "generic" },
        };

        var error = Assert.ThrowsExactly<RecognitionException>(() => S3Messages.TryRead(response, out _));
        Assert.AreEqual(RecognitionError.Rejected, error.Error);
    }

    [TestMethod]
    public void MatchWithoutATitleIsAChangedResponse()
    {
        var error = Assert.ThrowsExactly<RecognitionException>(
            () => S3Messages.TryRead(Samples.Match(new Proto.Song { Score = 1 }), out _));
        Assert.AreEqual(RecognitionError.ChangedResponse, error.Error);
    }

    [TestMethod]
    public async Task SendsHeaderAudioAndEndInOrder()
    {
        var service = new FakeService();
        service.Responses.Add(Samples.Match(Samples.ProtoSong("Found")));
        var sent = false;

        var song = await Recognizer(service).RecognizeAsync(
            Samples.Audio(2), Samples.Credentials, () => sent = true, CancellationToken.None);

        Assert.AreEqual("Found", song!.Title);
        Assert.IsTrue(sent);
        Assert.HasCount(4, service.Requests);
        Assert.AreEqual(S3Messages.Header(), service.Requests[0]);
        Assert.IsNotNull(service.Requests[1].Audio);
        Assert.AreEqual(1, service.Requests[3].EndOfAudio);
        Assert.AreEqual("test-key", service.Headers!.GetValue("x-goog-api-key"));
        Assert.AreEqual("com.example.app", service.Headers.GetValue("x-android-package"));
        Assert.AreEqual(new string('A', 40), service.Headers.GetValue("x-android-cert"));
    }

    [TestMethod]
    [DataRow(StatusCode.Unavailable, RecognitionError.NoNetwork)]
    [DataRow(StatusCode.DeadlineExceeded, RecognitionError.Timeout)]
    [DataRow(StatusCode.PermissionDenied, RecognitionError.Rejected)]
    [DataRow(StatusCode.Unimplemented, RecognitionError.ChangedResponse)]
    public async Task GrpcFailuresAreNamed(StatusCode status, RecognitionError expected)
    {
        var service = new FakeService { Failure = new RpcException(new Status(status, "detail")) };

        var error = await Assert.ThrowsExactlyAsync<RecognitionException>(() => Recognizer(service)
            .RecognizeAsync(Samples.Audio(1), Samples.Credentials, () => { }, CancellationToken.None));

        Assert.AreEqual(expected, error.Error);
    }

    [TestMethod]
    public async Task AudioFailureReachesTheCaller()
    {
        static async IAsyncEnumerable<byte[]> Broken()
        {
            await Task.Yield();
            yield return [1];
            throw new RecognitionException(RecognitionError.NoOutputDevice, "gone");
        }

        var error = await Assert.ThrowsExactlyAsync<RecognitionException>(() => Recognizer(new FakeService())
            .RecognizeAsync(Broken(), Samples.Credentials, () => { }, CancellationToken.None));

        Assert.AreEqual(RecognitionError.NoOutputDevice, error.Error);
    }

    [TestMethod]
    public void CredentialsAreTidiedAndChecked()
    {
        var pasted = new ApiCredentials(" key ", "com.example.app", string.Join(':', Enumerable.Repeat("ab", 20)));

        Assert.IsEmpty(CredentialValidator.Validate(pasted));
        Assert.AreEqual(new string('A', 1) + "B", CredentialValidator.Normalize(pasted).AndroidCert[..2]);
        Assert.HasCount(3, CredentialValidator.Validate(new ApiCredentials("", "nodots", "12")));
        Assert.DoesNotContain("key", pasted.ToString());
    }

    private static S3Recognizer Recognizer(FakeService service) =>
        new(new Proto.S3StubbyClientConnectorService.S3StubbyClientConnectorServiceClient(service));

    [GeneratedRegex(@"^[0-9a-f]{4}  ((?:[0-9a-f]{2} ){1,16})", RegexOptions.Multiline)]
    private static partial Regex DumpLine();
}

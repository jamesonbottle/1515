using Google.Protobuf;
using Proto = Speech.S3;

namespace SongTile.Core.Protocol;

/// <summary>Builds the request messages and reads the responses.</summary>
public static class S3Messages
{
    public static Proto.Request Header() => new()
    {
        Service = ProtocolConstants.Service,
        Version = ProtocolConstants.Version,
        Locale = new Proto.Locale
        {
            Item = new Proto.Locale.Types.Item
            {
                Language = ProtocolConstants.Language,
                F2 = ProtocolConstants.LocaleItemF2,
            },
        },
        Format = new Proto.AudioFormat
        {
            SampleRate = ProtocolConstants.SampleRate,
            Codec = ProtocolConstants.FormatCodec,
            Channels = ProtocolConstants.Channels,
        },
        Speech = new Proto.SpeechConfig
        {
            Lang = new Proto.SpeechConfig.Types.Lang
            {
                F2 = ProtocolConstants.SpeechLangF2,
                Language = ProtocolConstants.Language,
                Country = ProtocolConstants.Country,
                F13 = ProtocolConstants.SpeechLangF13,
            },
            Input = new Proto.SpeechConfig.Types.Input
            {
                Source = ProtocolConstants.InputSource,
                Codec = ProtocolConstants.InputCodec,
            },
            F3 = ProtocolConstants.SpeechF3,
            F10 = ProtocolConstants.SpeechF10,
        },
    };

    public static Proto.Request Audio(byte[] chunk) =>
        new() { Audio = new Proto.AudioChunk { Data = ByteString.CopyFrom(chunk) } };

    public static Proto.Request End() => new() { EndOfAudio = ProtocolConstants.EndOfAudio };

    /// <summary>
    /// Returns true when the response settles the search; <paramref name="song"/> is then the match,
    /// or null for "no match".
    /// </summary>
    public static bool TryRead(Proto.Response response, out RecognizedSong? song)
    {
        ArgumentNullException.ThrowIfNull(response);
        song = null;

        if (response.Error is not null || response.Status == ProtocolConstants.StatusError)
        {
            var code = response.HasErrorCode ? response.ErrorCode : response.Error?.Code ?? 0;
            throw new RecognitionException(RecognitionError.Rejected, $"The service returned error {code}.");
        }

        var matches = response.Result?.Matches;
        if (matches is { Songs.Count: > 0 })
        {
            song = Read(matches.Songs[0]);
            return true;
        }

        return matches?.NoMatch == ProtocolConstants.Flag
            || response.Done == ProtocolConstants.Flag
            || response.Status == ProtocolConstants.StatusDone;
    }

    private static RecognizedSong Read(Proto.Song match)
    {
        var data = match.Metadata;
        if (data is null || string.IsNullOrWhiteSpace(data.Title))
            throw new RecognitionException(RecognitionError.ChangedResponse, "A match had no title.");

        return new(
            data.Title,
            data.Artist,
            data.Album,
            NullIfEmpty(data.ArtworkUrl),
            data.HasTrackId && data.TrackId != 0 ? unchecked((long)data.TrackId) : null,
            NullIfEmpty(data.GoogleMid),
            NullIfEmpty(data.YoutubeId));
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}

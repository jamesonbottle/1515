using static SongTile.Core.Recognition.Google.ProtoWriter;

namespace SongTile.Core.Recognition.Google;

internal sealed record SoundSearchReply(IReadOnlyList<Song> Songs, bool IsFinal, ulong? ErrorCode);

/// <summary>Builds and reads the messages of one song search exchange.</summary>
internal static class SoundSearchMessages
{
    private const int LocaleField = 293000;
    private const int AudioFormatField = 293100;
    private const int AudioField = 293101;
    private const int SpeechField = 35351945;

    public static byte[] Header(string language, string country) =>
    [
        .. Text(1, "sound-search"),
        .. Number(2, 1),
        .. Message(LocaleField, Message(3, Text(1, language), Number(2, 2))),
        .. Message(AudioFormatField, Float(2, 16000), Number(3, 10), Number(4, 1)),
        .. Message(SpeechField,
            Message(1, Number(2, 0), Text(4, language), Text(7, country), Number(13, 3)),
            Message(2, Number(1, 1), Number(2, 9)),
            Number(3, 0),
            Text(10, "")),
    ];

    public static byte[] Audio(byte[] chunk) => Message(AudioField, Message(1, chunk));

    public static byte[] EndOfAudio() => Number(3, 1);

    public static SoundSearchReply Parse(byte[] data)
    {
        var reply = ProtoMessage.Decode(data);
        if (reply.GetMessage(6) is not null)
            return new([], IsFinal: true, ErrorCode: reply.GetNumber(2) ?? 0);

        var result = reply.GetMessage(SpeechField)?.GetMessage(1);
        var songs = result?.GetMessages(1)
            .Select(ParseSong)
            .OfType<Song>()
            .DistinctBy(s => (s.Title, s.Artist))
            .ToList() ?? [];

        var noMatch = result?.GetNumber(2) == 1;
        var done = reply.GetNumber(1) == 1;
        return new(songs, noMatch || done, ErrorCode: null);
    }

    private static Song? ParseSong(ProtoMessage match)
    {
        var info = match.GetMessage(3);
        return info?.GetText(2) is { } title
            ? new Song(title, info.GetText(1), info.GetText(3), info.GetText(9), info.GetText(22))
            : null;
    }
}

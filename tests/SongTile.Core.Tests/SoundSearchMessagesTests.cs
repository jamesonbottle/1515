using SongTile.Core.Recognition;
using SongTile.Core.Recognition.Google;
using static SongTile.Core.Recognition.Google.ProtoWriter;

namespace SongTile.Core.Tests;

public class SoundSearchMessagesTests
{
    [Fact]
    public void Header_matches_the_capture_in_the_protocol_notes()
    {
        var captured = Convert.FromHexString(
            "0a0c736f756e642d7365617263681001c2888f010b1a090a05656e2d55531002" +
            "e28e8f01091500007a46180a2001cad8ed86011b0a0f10002205656e2d55533a" +
            "025553680312040801100918005200");

        Assert.Equal(captured, SoundSearchMessages.Header("en-US", "US"));
    }

    [Fact]
    public void A_match_is_read_and_duplicates_are_merged()
    {
        var info = Message(3, Text(1, "Artist"), Text(2, "Title"), Text(3, "Album"), Text(22, "abc"));
        var match = Message(1, info);

        var reply = SoundSearchMessages.Parse(Message(35351945, Message(1, match, match)));

        Assert.Equal(new Song("Title", "Artist", "Album", null, "abc"), Assert.Single(reply.Songs));
    }

    [Fact]
    public void No_match_is_final()
    {
        var reply = SoundSearchMessages.Parse(Message(35351945, Message(1, Number(2, 1))));

        Assert.Empty(reply.Songs);
        Assert.True(reply.IsFinal);
    }

    [Fact]
    public void A_service_error_is_reported()
    {
        var reply = SoundSearchMessages.Parse([.. Number(1, 2), .. Number(2, 13), .. Message(6, Number(1, 13))]);

        Assert.Equal(13UL, reply.ErrorCode);
    }

    [Fact]
    public void A_truncated_message_is_rejected()
    {
        Assert.Throws<RecognitionException>(() => SoundSearchMessages.Parse([0x0a, 0x50, 0x01]));
    }
}

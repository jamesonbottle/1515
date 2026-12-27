using System.Buffers.Binary;
using System.Text;
using SongTile.Core.Audio;

namespace SongTile.Core.Tests;

public class OggOpusEncoderTests
{
    [Fact]
    public void Header_starts_the_stream_with_head_and_tags()
    {
        var header = new OggOpusEncoder().CreateHeader();
        var text = Encoding.ASCII.GetString(header);

        Assert.StartsWith("OggS", text);
        Assert.Contains("OpusHead", text);
        Assert.Contains("OpusTags", text);
        Assert.Equal(2, header[5]);   // beginning of stream
    }

    [Fact]
    public void One_page_is_emitted_for_each_200_ms()
    {
        var encoder = new OggOpusEncoder();

        var first = Assert.Single(encoder.Encode(Sample.Tone(3200)));
        var second = Assert.Single(encoder.Encode(Sample.Tone(3200)));

        Assert.Equal(9600, BinaryPrimitives.ReadInt64LittleEndian(first.AsSpan(6)));
        Assert.Equal(19200, BinaryPrimitives.ReadInt64LittleEndian(second.AsSpan(6)));
    }

    [Fact]
    public void Partial_frames_are_carried_over()
    {
        var encoder = new OggOpusEncoder();

        Assert.Empty(encoder.Encode(Sample.Tone(3199)));
        Assert.Single(encoder.Encode(Sample.Tone(1)));
    }

    [Fact]
    public void Page_checksum_is_valid()
    {
        var page = Assert.Single(new OggOpusEncoder().Encode(Sample.Tone()));
        var stored = BinaryPrimitives.ReadUInt32LittleEndian(page.AsSpan(22));
        page.AsSpan(22, 4).Clear();

        uint crc = 0;
        foreach (var b in page)
        {
            crc ^= (uint)b << 24;
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04C11DB7 : crc << 1;
        }

        Assert.Equal(crc, stored);
    }
}

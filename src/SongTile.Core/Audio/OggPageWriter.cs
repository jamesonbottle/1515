using System.Buffers.Binary;

namespace SongTile.Core.Audio;

[Flags]
internal enum OggPageFlags : byte
{
    None = 0,
    BeginningOfStream = 2,
}

/// <summary>Writes the pages of one logical Ogg stream (RFC 3533).</summary>
internal sealed class OggPageWriter(int serial)
{
    private static readonly uint[] CrcTable = CreateCrcTable();
    private int _sequence;

    public byte[] Write(IReadOnlyList<byte[]> packets, long granulePosition, OggPageFlags flags)
    {
        var lacing = new List<byte>();
        foreach (var packet in packets)
        {
            for (var left = packet.Length; left >= 255; left -= 255) lacing.Add(255);
            lacing.Add((byte)(packet.Length % 255));
        }

        var page = new byte[27 + lacing.Count + packets.Sum(p => p.Length)];
        "OggS"u8.CopyTo(page);
        page[5] = (byte)flags;
        BinaryPrimitives.WriteInt64LittleEndian(page.AsSpan(6), granulePosition);
        BinaryPrimitives.WriteInt32LittleEndian(page.AsSpan(14), serial);
        BinaryPrimitives.WriteInt32LittleEndian(page.AsSpan(18), _sequence++);
        page[26] = (byte)lacing.Count;
        lacing.CopyTo(page, 27);

        var offset = 27 + lacing.Count;
        foreach (var packet in packets)
        {
            packet.CopyTo(page, offset);
            offset += packet.Length;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(22), Crc(page));
        return page;
    }

    private static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc = 0;
        foreach (var b in data) crc = (crc << 8) ^ CrcTable[(crc >> 24) ^ b];
        return crc;
    }

    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var r = n << 24;
            for (var i = 0; i < 8; i++)
                r = (r & 0x80000000) != 0 ? (r << 1) ^ 0x04C11DB7 : r << 1;
            table[n] = r;
        }
        return table;
    }
}

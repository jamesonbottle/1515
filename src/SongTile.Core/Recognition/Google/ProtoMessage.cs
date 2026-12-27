using System.Text;

namespace SongTile.Core.Recognition.Google;

/// <summary>A decoded protobuf message. Fixed-width fields are skipped as nothing uses them.</summary>
internal sealed class ProtoMessage
{
    private readonly List<(int Field, ulong Number, byte[]? Bytes)> _fields;

    private ProtoMessage(List<(int, ulong, byte[]?)> fields) => _fields = fields;

    public static ProtoMessage Decode(byte[] data)
    {
        var fields = new List<(int, ulong, byte[]?)>();
        var position = 0;

        ulong ReadVarint()
        {
            ulong result = 0;
            for (var shift = 0; shift < 64 && position < data.Length; shift += 7)
            {
                var b = data[position++];
                result |= (ulong)(b & 0x7F) << shift;
                if (b < 0x80) return result;
            }
            throw Malformed();
        }

        byte[] Take(ulong count)
        {
            if (count > (ulong)(data.Length - position)) throw Malformed();
            var slice = data[position..(position + (int)count)];
            position += (int)count;
            return slice;
        }

        while (position < data.Length)
        {
            var key = ReadVarint();
            var field = (int)(key >> 3);
            switch (key & 7)
            {
                case 0: fields.Add((field, ReadVarint(), null)); break;
                case 1: Take(8); break;
                case 2: fields.Add((field, 0, Take(ReadVarint()))); break;
                case 5: Take(4); break;
                default: throw Malformed();
            }
        }
        return new ProtoMessage(fields);
    }

    public ulong? GetNumber(int field)
    {
        foreach (var (f, number, bytes) in _fields)
            if (f == field && bytes is null) return number;
        return null;
    }

    public string? GetText(int field) =>
        GetBytes(field).FirstOrDefault() is { Length: > 0 } bytes ? Encoding.UTF8.GetString(bytes) : null;

    public ProtoMessage? GetMessage(int field) => GetMessages(field).FirstOrDefault();

    public IEnumerable<ProtoMessage> GetMessages(int field) => GetBytes(field).Select(Decode);

    private IEnumerable<byte[]> GetBytes(int field) =>
        _fields.Where(f => f.Field == field && f.Bytes is not null).Select(f => f.Bytes!);

    private static RecognitionException Malformed() => new("Google sent a response SongTile couldn't read.");
}

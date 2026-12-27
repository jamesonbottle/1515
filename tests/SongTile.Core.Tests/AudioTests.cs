using System.Buffers.Binary;
using SongTile.Core.Audio;

namespace SongTile.Core.Tests;

[TestClass]
public sealed class AudioTests
{
    [TestMethod]
    public async Task ProducesOggPagesInShortStepsAndSmallChunks()
    {
        var chunks = new List<byte[]>();
        await foreach (var chunk in OggOpusPipeline.EncodeAsync(new Tone(seconds: 3))) chunks.Add(chunk);

        Assert.IsNotEmpty(chunks);
        Assert.IsTrue(chunks.All(c => c.Length <= AudioConstants.ChunkBytes));

        var stream = chunks.SelectMany(c => c).ToArray();
        var granules = PageGranules(stream);
        Assert.IsGreaterThan(5, granules.Count);
        for (var i = 1; i < granules.Count; i++)
            Assert.IsLessThanOrEqualTo(400 * 48, granules[i] - granules[i - 1], "A page holds more than 400 ms.");
    }

    // Walks the pages (RFC 3533) and returns each one's granule position.
    private static List<long> PageGranules(byte[] data)
    {
        var granules = new List<long>();
        for (var at = 0; at < data.Length;)
        {
            CollectionAssert.AreEqual("OggS"u8.ToArray(), data[at..(at + 4)]);
            granules.Add(BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(at + 6)));
            var segments = data[at + 26];
            var body = 0;
            for (var i = 0; i < segments; i++) body += data[at + 27 + i];
            at += 27 + segments + body;
        }
        return granules;
    }

    private sealed class Tone(int seconds) : IPcmReader
    {
        private int _left = seconds * 10;
        private int _sample;

        public int Read(byte[] buffer)
        {
            if (_left-- == 0) return 0;
            for (var i = 0; i < buffer.Length; i += 2)
            {
                var value = (short)(8000 * Math.Sin(2 * Math.PI * 440 * _sample++ / AudioConstants.SampleRate));
                BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(i), value);
            }
            return buffer.Length;
        }

        public void Dispose()
        {
        }
    }
}

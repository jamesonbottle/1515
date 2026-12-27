using System.Runtime.InteropServices;

namespace SongTile.Core.Audio;

public static class LevelMeter
{
    /// <summary>Loudest sample in the block, from 0 to 1.</summary>
    public static double Peak(ReadOnlySpan<byte> pcm)
    {
        var peak = 0;
        foreach (var sample in MemoryMarshal.Cast<byte, short>(pcm))
            peak = Math.Max(peak, Math.Abs((int)sample));
        return peak / 32768.0;
    }
}

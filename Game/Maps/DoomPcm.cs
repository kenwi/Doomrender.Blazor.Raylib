namespace Doomrender;

public static class DoomPcm
{
    // DS lumps are 8-bit mono PCM. An 8-byte header is followed by 16 pad samples,
    // the recording, and 16 more pad samples.
    public static bool TryRead(ReadOnlySpan<byte> lump, out int rate, out byte[] samples)
    {
        rate = 0;
        samples = [];
        if (lump.Length < 8 + 32) return false;
        if (BitConverter.ToUInt16(lump) != 3) return false;
        rate = BitConverter.ToUInt16(lump[2..]);
        int count = BitConverter.ToInt32(lump[4..]);
        if (rate < 1000 || count <= 32 || 8 + count > lump.Length) return false;
        samples = lump.Slice(8 + 16, count - 32).ToArray();
        return true;
    }
}

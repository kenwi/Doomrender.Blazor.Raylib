using System.Text;

namespace Doomrender;

public sealed class WadFile
{
    public string Kind { get; }
    public IReadOnlyList<WadLump> Lumps { get; }

    private WadFile(string kind, List<WadLump> lumps)
    {
        Kind = kind;
        Lumps = lumps;
    }

    public static WadFile Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < 12) throw new InvalidDataException("WAD header is truncated");
        var kind = Encoding.ASCII.GetString(data[..4]);
        if (kind is not ("IWAD" or "PWAD")) throw new InvalidDataException("Not a WAD file");
        int count = BitConverter.ToInt32(data[4..]);
        int directory = BitConverter.ToInt32(data[8..]);
        if (count < 0 || directory < 12 || directory + count * 16L > data.Length)
            throw new InvalidDataException("WAD directory is invalid");
        var lumps = new List<WadLump>(count);
        for (int i = 0; i < count; i++)
        {
            int entry = directory + i * 16;
            int position = BitConverter.ToInt32(data[entry..]);
            int size = BitConverter.ToInt32(data[(entry + 4)..]);
            if (position < 0 || size < 0 || position + (long)size > data.Length)
                throw new InvalidDataException("WAD lump is out of range");
            lumps.Add(new WadLump(ReadName(data.Slice(entry + 8, 8)), position, size));
        }
        return new WadFile(kind, lumps);
    }

    public string[] MapNames()
    {
        var names = new List<string>();
        foreach (var lump in Lumps)
            if (IsMapMarker(lump.Name)) names.Add(lump.Name);
        return [.. names];
    }

    public int MapIndex(string name)
    {
        for (int i = 0; i < Lumps.Count; i++)
            if (Lumps[i].Name == name) return i;
        throw new InvalidDataException($"Missing map {name}");
    }

    public ReadOnlySpan<byte> Bytes(ReadOnlySpan<byte> data, WadLump lump) =>
        data.Slice(lump.Position, lump.Size);

    public static bool IsMapMarker(string name) =>
        name.Length == 5 && name.StartsWith("MAP", StringComparison.Ordinal) &&
        char.IsDigit(name[3]) && char.IsDigit(name[4]) ||
        name.Length == 4 && name[0] == 'E' && name[2] == 'M' &&
        char.IsDigit(name[1]) && char.IsDigit(name[3]);

    private static string ReadName(ReadOnlySpan<byte> raw)
    {
        int length = raw.IndexOf((byte)0);
        if (length < 0) length = raw.Length;
        return Encoding.ASCII.GetString(raw[..length]);
    }
}

public readonly record struct WadLump(string Name, int Position, int Size);

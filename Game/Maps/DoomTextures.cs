namespace Doomrender;

public sealed class DoomSurface
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Rgba { get; }
    public bool Masked { get; }

    public DoomSurface(int width, int height, byte[] rgba, bool masked = false)
    {
        Width = width;
        Height = height;
        Rgba = rgba;
        Masked = masked;
    }
}

public static class DoomTextures
{
    public static DoomSurface Flat(ReadOnlySpan<byte> flat, ReadOnlySpan<byte> playpal)
    {
        if (flat.Length < 4096) throw new InvalidDataException("Flat is truncated");
        if (playpal.Length < 768) throw new InvalidDataException("PLAYPAL is truncated");
        var rgba = new byte[64 * 64 * 4];
        for (int i = 0; i < 4096; i++)
            Write(rgba, i, flat[i], playpal, 255);
        return new DoomSurface(64, 64, rgba);
    }

    public static Dictionary<string, TextureDef> ReadWalls(WadFile wad, byte[] data)
    {
        var names = ReadPnames(wad, data);
        var walls = new Dictionary<string, TextureDef>(StringComparer.Ordinal);
        foreach (string lump in new[] { "TEXTURE1", "TEXTURE2" })
        {
            if (!DoomSprites.TryLump(wad, lump, out var entry)) continue;
            ReadTextureLump(data.AsSpan(entry.Position, entry.Size), names, walls);
        }
        return walls;
    }

    public static DoomSurface Compose(TextureDef texture, WadFile wad, byte[] data, ReadOnlySpan<byte> playpal)
    {
        var rgba = new byte[texture.Width * texture.Height * 4];
        bool masked = false;
        foreach (var patch in texture.Patches)
        {
            if (!DoomSprites.TryLump(wad, patch.Name, out var lump)) continue;
            DoomPicture picture;
            try { picture = DoomPicture.Decode(data.AsSpan(lump.Position, lump.Size), playpal); }
            catch (InvalidDataException) { continue; }
            for (int y = 0; y < picture.Height; y++)
            for (int x = 0; x < picture.Width; x++)
            {
                int dx = patch.X + x, dy = patch.Y + y;
                if ((uint)dx >= (uint)texture.Width || (uint)dy >= (uint)texture.Height) continue;
                int src = (y * picture.Width + x) * 4;
                if (picture.Rgba[src + 3] == 0) { masked = true; continue; }
                int dst = (dy * texture.Width + dx) * 4;
                rgba[dst] = picture.Rgba[src];
                rgba[dst + 1] = picture.Rgba[src + 1];
                rgba[dst + 2] = picture.Rgba[src + 2];
                rgba[dst + 3] = 255;
            }
        }
        for (int i = 3; i < rgba.Length; i += 4)
            if (rgba[i] == 0) masked = true;
        return new DoomSurface(texture.Width, texture.Height, rgba, masked);
    }

    private static string[] ReadPnames(WadFile wad, byte[] data)
    {
        if (!DoomSprites.TryLump(wad, "PNAMES", out var lump))
            throw new InvalidDataException("PNAMES is missing");
        var raw = data.AsSpan(lump.Position, lump.Size);
        if (raw.Length < 4) throw new InvalidDataException("PNAMES is truncated");
        int count = BitConverter.ToInt32(raw);
        if (count < 0 || 4 + count * 8 > raw.Length) throw new InvalidDataException("PNAMES size");
        var names = new string[count];
        for (int i = 0; i < count; i++)
            names[i] = ReadName(raw.Slice(4 + i * 8, 8));
        return names;
    }

    private static void ReadTextureLump(ReadOnlySpan<byte> raw, string[] pnames, Dictionary<string, TextureDef> walls)
    {
        if (raw.Length < 4) throw new InvalidDataException("TEXTURE lump is truncated");
        int count = BitConverter.ToInt32(raw);
        if (count < 0 || 4 + count * 4 > raw.Length) throw new InvalidDataException("TEXTURE directory is invalid");
        for (int i = 0; i < count; i++)
        {
            int offset = BitConverter.ToInt32(raw[(4 + i * 4)..]);
            if (offset < 0 || offset + 22 > raw.Length) throw new InvalidDataException("TEXTURE entry is out of range");
            string name = ReadName(raw.Slice(offset, 8));
            int width = BitConverter.ToInt16(raw[(offset + 12)..]);
            int height = BitConverter.ToInt16(raw[(offset + 14)..]);
            int patches = BitConverter.ToInt16(raw[(offset + 20)..]);
            if (width <= 0 || height <= 0 || patches < 0 || offset + 22 + patches * 10 > raw.Length)
                throw new InvalidDataException($"TEXTURE {name} is invalid");
            var list = new TexturePatch[patches];
            for (int p = 0; p < patches; p++)
            {
                int at = offset + 22 + p * 10;
                int patch = BitConverter.ToInt16(raw[(at + 4)..]);
                list[p] = new TexturePatch(
                    BitConverter.ToInt16(raw[at..]),
                    BitConverter.ToInt16(raw[(at + 2)..]),
                    (uint)patch < (uint)pnames.Length ? pnames[patch] : "");
            }
            walls[name] = new TextureDef(name, width, height, list);
        }
    }

    private static void Write(byte[] rgba, int index, byte color, ReadOnlySpan<byte> playpal, byte alpha)
    {
        int o = index * 4, c = color * 3;
        rgba[o] = playpal[c];
        rgba[o + 1] = playpal[c + 1];
        rgba[o + 2] = playpal[c + 2];
        rgba[o + 3] = alpha;
    }

    private static string ReadName(ReadOnlySpan<byte> raw)
    {
        int length = raw.IndexOf((byte)0);
        if (length < 0) length = raw.Length;
        return System.Text.Encoding.ASCII.GetString(raw[..length]).Trim();
    }
}

public readonly record struct TexturePatch(int X, int Y, string Name);
public sealed record TextureDef(string Name, int Width, int Height, TexturePatch[] Patches);

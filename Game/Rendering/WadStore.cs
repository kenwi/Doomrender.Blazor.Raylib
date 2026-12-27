using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class WadStore
{
    public byte[]? Bytes { get; private set; }
    public WadFile? File { get; private set; }
    public byte[]? Palette { get; private set; }
    public Dictionary<string, TextureDef> Walls { get; } = new(StringComparer.Ordinal);
    private bool loaded;

    public bool EnsureLoaded()
    {
        if (loaded) return Bytes != null && File != null && Palette != null;
        loaded = true;
        if (!R.FileExists("assets/DOOM2.WAD")) return false;
        unsafe
        {
            int size = 0;
            byte* data = R.LoadFileData("assets/DOOM2.WAD", ref size);
            if (data == null || size <= 0) return false;
            Bytes = new byte[size];
            new ReadOnlySpan<byte>(data, size).CopyTo(Bytes);
            R.UnloadFileData(data);
        }
        try
        {
            File = WadFile.Read(Bytes);
            if (!DoomSprites.TryLump(File, "PLAYPAL", out var lump)) return false;
            Palette = Bytes.AsSpan(lump.Position, Math.Min(lump.Size, 768)).ToArray();
            foreach (var wall in DoomTextures.ReadWalls(File, Bytes))
                Walls[wall.Key] = wall.Value;
            return true;
        }
        catch (InvalidDataException)
        {
            Bytes = null;
            File = null;
            Palette = null;
            return false;
        }
    }
}

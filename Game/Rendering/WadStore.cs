namespace Doomrender;

internal sealed class WadStore
{
    public byte[]? Bytes { get; private set; }
    public WadFile? File { get; private set; }
    public byte[]? Palette { get; private set; }
    public Dictionary<string, TextureDef> Walls { get; } = new(StringComparer.Ordinal);
    public int Generation { get; private set; } = -1;

    public bool EnsureLoaded()
    {
        ActiveWad.EnsureDefault();
        if (Generation == ActiveWad.Generation && Bytes != null && File != null && Palette != null)
            return true;
        Generation = ActiveWad.Generation;
        Bytes = null;
        File = null;
        Palette = null;
        Walls.Clear();
        if (ActiveWad.Bytes == null || ActiveWad.File == null) return false;
        try
        {
            Bytes = ActiveWad.Bytes;
            File = ActiveWad.File;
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
            Walls.Clear();
            return false;
        }
    }
}

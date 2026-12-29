namespace Doomrender;

// Textures and sprites from the loaded WAD that the editor can assign.
public static class WadCatalog
{
    private static int generation = -1;
    private static string[] walls = [];
    private static string[] flats = [];
    private static string[] sprites = [];

    public static string[] Walls { get { Refresh(); return walls; } }
    public static string[] Flats { get { Refresh(); return flats; } }
    public static string[] Sprites { get { Refresh(); return sprites; } }

    private static void Refresh()
    {
        if (generation == ActiveWad.Generation) return;
        generation = ActiveWad.Generation;
        walls = [];
        flats = [];
        sprites = [];
        if (ActiveWad.File == null || ActiveWad.Bytes == null) return;
        var wad = ActiveWad.File;
        var bytes = ActiveWad.Bytes;
        try
        {
            walls = [.. DoomTextures.ReadWalls(wad, bytes).Keys.Order(StringComparer.Ordinal)];
        }
        catch (InvalidDataException)
        {
            walls = [];
        }
        var patches = Between(wad, PatchStart, PatchEnd);
        if (patches.Length > 0)
        {
            var known = new HashSet<string>(walls, StringComparer.Ordinal);
            walls = [.. walls.Concat(patches.Where(name => known.Add(name)))];
        }
        flats = Between(wad, FlatStart, FlatEnd);
        sprites = Families(wad);
    }

    private static string[] Families(WadFile wad)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        bool inside = false;
        bool saw = false;
        foreach (var lump in wad.Lumps)
        {
            if (SpriteStart(lump.Name)) { inside = true; saw = true; continue; }
            if (SpriteEnd(lump.Name)) { inside = false; continue; }
            if (inside) AddFamily(names, lump);
        }
        if (!saw)
            foreach (var lump in wad.Lumps) AddFamily(names, lump);
        return [.. names];
    }

    private static void AddFamily(SortedSet<string> names, WadLump lump)
    {
        if (lump.Size <= 0 || lump.Name.Length < 6) return;
        if (!char.IsAsciiLetterOrDigit(lump.Name[4]) || !char.IsDigit(lump.Name[5])) return;
        names.Add(lump.Name[..4]);
    }

    private static string[] Between(WadFile wad, Func<string, bool> start, Func<string, bool> end)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        bool inside = false;
        foreach (var lump in wad.Lumps)
        {
            if (start(lump.Name)) { inside = true; continue; }
            if (end(lump.Name)) { inside = false; continue; }
            if (!inside || lump.Size <= 0 || lump.Name.Length == 0) continue;
            if (seen.Add(lump.Name)) names.Add(lump.Name);
        }
        names.Sort(StringComparer.Ordinal);
        return [.. names];
    }

    private static bool FlatStart(string name) =>
        name is "F_START" or "FF_START" or "F1_START" or "F2_START" or "F3_START";
    private static bool FlatEnd(string name) =>
        name is "F_END" or "FF_END" or "F1_END" or "F2_END" or "F3_END";
    private static bool PatchStart(string name) =>
        name is "P_START" or "PP_START" or "P1_START" or "P2_START" or "P3_START";
    private static bool PatchEnd(string name) =>
        name is "P_END" or "PP_END" or "P1_END" or "P2_END" or "P3_END";
    private static bool SpriteStart(string name) =>
        name is "S_START" or "SS_START" or "S1_START" or "S2_START" or "S3_START";
    private static bool SpriteEnd(string name) =>
        name is "S_END" or "SS_END" or "S1_END" or "S2_END" or "S3_END";
}

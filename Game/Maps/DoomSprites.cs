namespace Doomrender;

public static class DoomSprites
{
    public static string? FindFrame(WadFile wad, string prefix)
    {
        string? fallback = null;
        foreach (var lump in wad.Lumps)
        {
            if (lump.Size <= 0 || lump.Name.Length < 5) continue;
            if (!lump.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (lump.Name.Length >= 6 && lump.Name[4] == 'A' && lump.Name[5] is '0' or '1')
                return lump.Name;
            fallback ??= lump.Name;
        }
        return fallback;
    }

    public static bool TryLump(WadFile wad, string name, out WadLump lump)
    {
        bool found = false;
        lump = default;
        foreach (var candidate in wad.Lumps)
        {
            if (candidate.Name != name || candidate.Size <= 0) continue;
            lump = candidate;
            found = true;
        }
        return found;
    }
}

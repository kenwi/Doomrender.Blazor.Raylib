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

    public static string Key(string frame) => frame.Length >= 5 ? frame[..5] : frame;

    // Every frame letter present for this sprite family, including letters that
    // only appear as the mirrored half of a paired lump such as BOS2A2C8.
    public static string[] Animations(WadFile wad, string frame)
    {
        if (frame.Length < 4) return [];
        string prefix = frame[..4];
        var letters = new SortedSet<char>();
        foreach (var lump in wad.Lumps)
        {
            if (lump.Size <= 0 || lump.Name.Length < 6) continue;
            if (!lump.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            letters.Add(lump.Name[4]);
            if (lump.Name.Length >= 8) letters.Add(lump.Name[6]);
        }
        return [.. letters.Select(letter => prefix + letter)];
    }

    // Doom rotation 1 faces the viewer, 5 faces away. Paired lumps such as
    // TROOA2A8 store rotation 8 as a mirror of rotation 2. Mixed pairs such as
    // BOS2A2C8 store a second frame letter on the mirrored half.
    public static int Rotation(float facing, float view)
    {
        float diff = facing - view + 202.5f * MathF.PI / 180f;
        float turn = MathF.Tau;
        diff %= turn;
        if (diff < 0) diff += turn;
        return (int)(diff / (MathF.PI / 4f)) % 8 + 1;
    }

    public static bool TryRotation(WadFile wad, string frame, int rotation, out string lump, out bool flip)
    {
        lump = frame;
        flip = false;
        if (frame.Length < 5 || rotation is < 1 or > 8) return TryLump(wad, frame, out _);
        string prefix = frame[..4];
        char letter = frame[4];
        string? any = null;
        bool anyFlip = false;
        string? plain = null;
        bool plainFlip = false;
        char want = (char)('0' + rotation);
        foreach (var candidate in wad.Lumps)
        {
            if (candidate.Size <= 0 || candidate.Name.Length < 6) continue;
            if (!candidate.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            bool first = candidate.Name[4] == letter;
            bool second = candidate.Name.Length >= 8 && candidate.Name[6] == letter;
            if (!first && !second) continue;
            if (any == null)
            {
                any = candidate.Name;
                anyFlip = !first && second;
            }
            if (first && candidate.Name[5] == '0')
            {
                lump = candidate.Name;
                flip = false;
                return true;
            }
            if (second && candidate.Name[7] == '0')
            {
                lump = candidate.Name;
                flip = true;
                return true;
            }
            if (first && candidate.Name[5] == want)
            {
                lump = candidate.Name;
                flip = false;
                return true;
            }
            if (second && candidate.Name[7] == want)
            {
                lump = candidate.Name;
                flip = true;
                return true;
            }
            if (first && candidate.Name[5] == '1')
            {
                plain = candidate.Name;
                plainFlip = false;
            }
            else if (plain == null && second && candidate.Name[7] == '1')
            {
                plain = candidate.Name;
                plainFlip = true;
            }
        }
        if (plain != null) { lump = plain; flip = plainFlip; return true; }
        if (any != null) { lump = any; flip = anyFlip; return true; }
        return false;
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

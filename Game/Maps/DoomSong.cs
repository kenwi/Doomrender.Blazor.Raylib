namespace Doomrender;

public readonly record struct SongEvent(float Time, int Channel, SongKind Kind, int A, int B);

public enum SongKind { NoteOn, NoteOff, Volume, Program, Bend, End }

public static class DoomSong
{
    private static readonly string[] Doom2 =
    [
        "D_RUNNIN", "D_STALKS", "D_COUNTD", "D_BETWEE", "D_DOOM", "D_THE_DA", "D_SHAWN", "D_DDTBLU",
        "D_IN_CIT", "D_DEAD", "D_STLKS2", "D_THEDA2", "D_DOOM2", "D_DDTBL2", "D_RUNNI2", "D_DEAD2",
        "D_STLKS3", "D_ROMERO", "D_SHAWN2", "D_MESSAG", "D_COUNT2", "D_DDTBL3", "D_AMPIE", "D_THEDA3",
        "D_ADRIAN", "D_MESSG2", "D_ROMER2", "D_TENSE", "D_SHAWN3", "D_OPENIN", "D_EVIL", "D_ULTIMA"
    ];

    private static readonly string[] Extras = ["D_DM2TTL", "D_DM2INT", "D_READ_M"];

    // Map songs first, then the title, intermission, and read-this tracks.
    // Later maps reuse earlier songs under a new lump name. Those copies are skipped.
    public static string[] Playlist(WadFile wad, byte[] bytes)
    {
        var names = new List<string>();
        var seen = new List<WadLump>();
        void Consider(string name)
        {
            WadLump? found = null;
            foreach (var lump in wad.Lumps)
                if (lump.Name == name && lump.Size > 16) { found = lump; break; }
            if (found == null) return;
            foreach (var prior in seen)
            {
                if (prior.Size != found.Value.Size) continue;
                if (bytes.AsSpan(prior.Position, prior.Size).SequenceEqual(bytes.AsSpan(found.Value.Position, found.Value.Size)))
                    return;
            }
            seen.Add(found.Value);
            names.Add(name);
        }
        foreach (var name in Doom2) Consider(name);
        foreach (var name in Extras) Consider(name);
        foreach (var lump in wad.Lumps)
            if (lump.Name.StartsWith("D_", StringComparison.Ordinal)) Consider(lump.Name);
        return [.. names];
    }

    public static string? ForMap(string name)
    {
        if (name.Length == 5 && name.StartsWith("MAP", StringComparison.Ordinal) &&
            int.TryParse(name.AsSpan(3), out int map) && map is >= 1 and <= 32)
            return Doom2[map - 1];
        return null;
    }

    // MUS delays are 140 Hz ticks, the same clock DMX used to mix music.
    public static SongEvent[] Read(ReadOnlySpan<byte> lump)
    {
        if (lump.Length < 16 || lump[0] != (byte)'M' || lump[1] != (byte)'U' || lump[2] != (byte)'S' || lump[3] != 0x1a)
            return [];
        int start = BitConverter.ToUInt16(lump[6..]);
        if (start <= 0 || start >= lump.Length) return [];
        var events = new List<SongEvent>();
        int cursor = start;
        float time = 0;
        while (cursor < lump.Length && events.Count < 100000)
        {
            byte packed = lump[cursor++];
            int channel = packed & 0x0f;
            int type = (packed >> 4) & 0x07;
            bool last = (packed & 0x80) != 0;
            switch (type)
            {
                case 0:
                    if (cursor >= lump.Length) return [.. events];
                    events.Add(new(time, channel, SongKind.NoteOff, lump[cursor++] & 127, 0));
                    break;
                case 1:
                    if (cursor >= lump.Length) return [.. events];
                    byte note = lump[cursor++];
                    int velocity = 100;
                    if ((note & 0x80) != 0)
                    {
                        if (cursor >= lump.Length) return [.. events];
                        velocity = lump[cursor++] & 127;
                    }
                    events.Add(new(time, channel, SongKind.NoteOn, note & 127, velocity));
                    break;
                case 2:
                    if (cursor >= lump.Length) return [.. events];
                    events.Add(new(time, channel, SongKind.Bend, lump[cursor++], 0));
                    break;
                case 3:
                    if (cursor >= lump.Length) return [.. events];
                    cursor++;
                    break;
                case 4:
                    if (cursor + 1 >= lump.Length) return [.. events];
                    int controller = lump[cursor++];
                    int value = lump[cursor++];
                    if (controller == 0) events.Add(new(time, channel, SongKind.Program, value & 127, 0));
                    else if (controller == 3) events.Add(new(time, channel, SongKind.Volume, value & 127, 0));
                    break;
                case 6:
                    events.Add(new(time, channel, SongKind.End, 0, 0));
                    return [.. events];
                default:
                    return [.. events];
            }
            if (!last) continue;
            int delay = 0;
            for (int guard = 0; cursor < lump.Length && guard < 4; guard++)
            {
                byte tick = lump[cursor++];
                delay = delay * 128 + (tick & 0x7f);
                if ((tick & 0x80) == 0) break;
            }
            time += delay / 140f;
        }
        return [.. events];
    }
}

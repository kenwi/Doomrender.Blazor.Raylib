using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

// The WAD currently used for maps, textures, sprites, sounds, and music.
public static class ActiveWad
{
    public static string Name { get; private set; } = "";
    public static byte[]? Bytes { get; private set; }
    public static WadFile? File { get; private set; }
    public static string[] Maps { get; private set; } = [];
    public static int Generation { get; private set; }
    private static bool held;

    public static void EnsureDefault()
    {
        if (Bytes != null || held) return;
        if (ReadAsset("DOOM2.WAD") is { } bytes)
            Use("DOOM2.WAD", bytes);
    }

    public static void Clear()
    {
        Name = "";
        Bytes = null;
        File = null;
        Maps = [];
        held = true;
        Generation++;
    }

    public static void Use(string name, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var file = WadFile.Read(bytes);
        var maps = file.MapNames();
        if (maps.Length == 0) throw new InvalidDataException("WAD has no maps");
        Name = FileName(name);
        Bytes = bytes;
        File = file;
        Maps = maps;
        held = false;
        Generation++;
    }

    public static byte[]? ReadAsset(string name)
    {
        foreach (var candidate in Candidates(name))
        {
            string path = "assets/" + candidate;
            if (!R.FileExists(path)) continue;
            unsafe
            {
                int size = 0;
                byte* data = R.LoadFileData(path, ref size);
                if (data == null || size <= 0) continue;
                var bytes = new byte[size];
                new ReadOnlySpan<byte>(data, size).CopyTo(bytes);
                R.UnloadFileData(data);
                return bytes;
            }
        }
        return null;
    }

    public static string FileName(string name)
    {
        name = Path.GetFileName(name.Trim());
        if (name.Length == 0) throw new InvalidDataException("Type a WAD name");
        if (!name.EndsWith(".wad", StringComparison.OrdinalIgnoreCase)) name += ".wad";
        return name;
    }

    private static IEnumerable<string> Candidates(string name)
    {
        string file = FileName(name);
        yield return file;
        string upper = file.ToUpperInvariant();
        if (upper != file) yield return upper;
        string lower = file.ToLowerInvariant();
        if (lower != file && lower != upper) yield return lower;
    }
}

namespace Doomrender;

public static class LocalMaps
{
    public static void Configure(string path)
    {
        var file = Path.GetFullPath(path);
        Console.WriteLine($"Doomrender map: {file}");
        MapFiles.Configure(text => Save(file, text), () => ValueTask.FromResult<string?>(File.ReadAllText(file)));

        var folder = Path.Combine(Path.GetDirectoryName(file)!, "Maps");
        MapLibrary.Configure(Names, name => File.ReadAllText(MapPath(name)), (name, json) => Save(MapPath(name), json));
        WadFiles.Configure(ReadWad);

        string[] Names()
        {
            CheckFolder();
            if (!Directory.Exists(folder)) return [];
            var names = new List<string>();
            foreach (var entry in new DirectoryInfo(folder).EnumerateFiles("*.json"))
            {
                var name = Path.GetFileNameWithoutExtension(entry.Name).TrimStart('@');
                if (FileName(name) == entry.Name && !entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    names.Add(name);
            }
            return names.ToArray();
        }

        void CheckFolder()
        {
            if (new DirectoryInfo(folder).LinkTarget != null)
                throw new IOException("The map library cannot be a symbolic link.");
        }

        string MapPath(string name)
        {
            CheckFolder();
            var path = Path.Combine(folder, FileName(name));
            if (new FileInfo(path).LinkTarget != null)
                throw new IOException("A map cannot be a symbolic link.");
            if (File.Exists(path) && !Directory.EnumerateFiles(folder, FileName(name)).Contains(path, StringComparer.Ordinal))
                throw new IOException("A map with different capitalization already exists.");
            return path;
        }
    }

    // Escape Windows device names with a character that cannot occur in a map name.
    private static string FileName(string name)
    {
        var upper = name.ToUpperInvariant();
        var device = upper is "CON" or "PRN" or "AUX" or "NUL" ||
            (upper.Length == 4 && upper[..3] is "COM" or "LPT" && char.IsAsciiDigit(upper[3]));
        return (device ? "@" : "") + name + ".json";
    }

    private static byte[]? ReadWad(string name)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0) return null;
        if (trimmed.Contains('/') || trimmed.Contains('\\') || Path.IsPathRooted(trimmed))
            return File.Exists(trimmed) ? File.ReadAllBytes(trimmed) : null;
        string file = ActiveWad.FileName(trimmed);
        foreach (var folder in new[] { "assets", "Assets", "." })
        {
            foreach (var candidate in new[] { file, file.ToUpperInvariant(), file.ToLowerInvariant() }.Distinct())
            {
                string path = Path.Combine(folder, candidate);
                if (File.Exists(path)) return File.ReadAllBytes(path);
            }
        }
        return ActiveWad.ReadAsset(file);
    }

    private static void Save(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = $"{file}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, text);
            File.Move(temp, file, true);
        }
        finally
        {
            File.Delete(temp);
        }
        Console.WriteLine($"Saved {file}");
    }
}

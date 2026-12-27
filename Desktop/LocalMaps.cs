namespace Doomrender;

public static class LocalMaps
{
    public static void Configure(string path)
    {
        var file = Path.GetFullPath(path);
        Console.WriteLine($"Doomrender map: {file}");
        MapFiles.Configure(text =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var temp = $"{file}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temp,text);
                File.Move(temp,file,true);
            }
            finally
            {
                File.Delete(temp);
            }
            Console.WriteLine($"Saved {file}");
        }, () => ValueTask.FromResult<string?>(File.ReadAllText(file)));
    }
}

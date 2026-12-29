namespace Doomrender;

public static class WadFiles
{
    public static Action<string, byte[]>? Received { get; set; }
    public static Action<string>? Failed { get; set; }
    public static bool UploadPreferred { get; private set; }

    private static Func<string, byte[]?> _read = _ => null;
    private static Func<ValueTask<(string Name, byte[] Bytes)?>>? _pick;

    public static void Configure(Func<string, byte[]?> read,
        Func<ValueTask<(string Name, byte[] Bytes)?>>? pick = null, bool uploadPreferred = false)
    {
        _read = read;
        _pick = pick;
        UploadPreferred = uploadPreferred;
    }

    public static void Load(string name)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(name) && _read(name) is { } bytes)
            {
                Received?.Invoke(ActiveWad.FileName(name), bytes);
                return;
            }
            if (_pick != null)
            {
                Pick();
                return;
            }
            Failed?.Invoke(string.IsNullOrWhiteSpace(name) ? "Type a WAD name" : $"{ActiveWad.FileName(name)} was not found");
        }
        catch (Exception error)
        {
            Failed?.Invoke($"WAD load failed: {error.Message}");
        }
    }

    public static async void Pick()
    {
        if (_pick == null)
        {
            Failed?.Invoke("WAD upload is not available");
            return;
        }
        try
        {
            if (await _pick() is { } wad)
                Received?.Invoke(wad.Name, wad.Bytes);
        }
        catch (Exception error)
        {
            Failed?.Invoke($"WAD load failed: {error.Message}");
        }
    }
}

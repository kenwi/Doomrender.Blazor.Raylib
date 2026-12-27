namespace Doomrender;

public static class MapFiles
{
    public static Action<string>? Received { get; set; }
    public static Action<string>? Failed { get; set; }

    private static Action<string> _save = _ => throw new InvalidOperationException("No map storage configured.");
    private static Func<ValueTask<string?>> _load = () => throw new InvalidOperationException("No map storage configured.");
    public static void Configure(Action<string> save, Func<ValueTask<string?>> load)
    {
        _save = save;
        _load = load;
    }

    public static void Save(string json)
    {
        try
        {
            _save(json);
        }
        catch (Exception error)
        {
            Failed?.Invoke($"Save failed: {error.Message}");
        }
    }

    public static async void Load()
    {
        try
        {
            // Cancelling the browser picker returns null, not an empty map.
            if (await _load() is string json)
                Received?.Invoke(json);
        }
        catch (Exception error)
        {
            Failed?.Invoke($"Load failed: {error.Message}");
        }
    }

}

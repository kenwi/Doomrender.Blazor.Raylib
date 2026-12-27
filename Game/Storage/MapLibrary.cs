namespace Doomrender;

public static class MapLibrary
{
    private static Func<string[]> _names = () => throw new InvalidOperationException("No map library configured.");
    private static Func<string, string> _read = _ => throw new InvalidOperationException("No map library configured.");
    private static Action<string, string> _write = (_, _) => throw new InvalidOperationException("No map library configured.");

    public static void Configure(Func<string[]> names, Func<string, string> read, Action<string, string> write)
    {
        _names = names;
        _read = read;
        _write = write;
    }

    public static bool ValidName(string name) =>
        name is { Length: >= 1 and <= 32 } && name[0] != ' ' && name[^1] != ' ' &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_');

    public static string[] Names() => _names().Where(ValidName)
        .Order(StringComparer.OrdinalIgnoreCase).ThenBy(name => name, StringComparer.Ordinal).ToArray();

    public static string Read(string name) => _read(CheckedName(name));

    public static void Write(string name, string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        _write(CheckedName(name), json);
    }

    private static string CheckedName(string name) =>
        ValidName(name) ? name : throw new ArgumentException("Invalid map name.", nameof(name));
}

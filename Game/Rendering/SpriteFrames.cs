namespace Doomrender;

internal static class SpriteFrames
{
    private static readonly WadStore store = new();

    public static string[] For(string? frame)
    {
        if (string.IsNullOrEmpty(frame) || frame.Length < 5) return [];
        if (!store.EnsureLoaded() || store.File == null) return [];
        return DoomSprites.Animations(store.File, frame);
    }
}

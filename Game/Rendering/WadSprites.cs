using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class WadSprites : IDisposable
{
    private readonly record struct Frame(Texture2D Texture, int Width, int Height, int Left, int Top);
    private readonly WadStore store;
    private readonly Dictionary<string, Frame> frames = new(StringComparer.Ordinal);

    public WadSprites(WadStore store) => this.store = store;

    public bool TryGet(string name, out Texture2D texture, out Vector2 size, out Vector2 origin)
    {
        texture = default;
        size = origin = default;
        if (!store.EnsureLoaded() || store.File == null || store.Bytes == null || store.Palette == null)
            return false;
        if (!frames.TryGetValue(name, out var frame))
        {
            if (!DoomSprites.TryLump(store.File, name, out var lump)) return false;
            try
            {
                var picture = DoomPicture.Decode(store.Bytes.AsSpan(lump.Position, lump.Size), store.Palette);
                frame = Upload(picture);
                frames[name] = frame;
            }
            catch (InvalidDataException)
            {
                return false;
            }
        }
        texture = frame.Texture;
        size = new Vector2(frame.Width, frame.Height) * DoomMap.Scale;
        origin = new Vector2(frame.Left, frame.Height - frame.Top) * DoomMap.Scale;
        return true;
    }

    private static unsafe Frame Upload(DoomPicture picture)
    {
        var image = R.GenImageColor(picture.Width, picture.Height, Color.Blank);
        var pixels = (Color*)image.Data;
        for (int i = 0; i < picture.Width * picture.Height; i++)
        {
            int o = i * 4;
            pixels[i] = new Color(picture.Rgba[o], picture.Rgba[o + 1], picture.Rgba[o + 2], picture.Rgba[o + 3]);
        }
        var texture = R.LoadTextureFromImage(image);
        R.UnloadImage(image);
        R.SetTextureFilter(texture, TextureFilter.Point);
        return new Frame(texture, picture.Width, picture.Height, picture.Left, picture.Top);
    }

    public void Dispose()
    {
        foreach (var frame in frames.Values) R.UnloadTexture(frame.Texture);
        frames.Clear();
    }
}

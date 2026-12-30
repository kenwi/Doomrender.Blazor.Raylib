using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class WadSprites : IDisposable
{
    private readonly record struct Frame(Texture2D Texture, int Width, int Height, int Left, int Top, int Overhang, byte[] Rgba);
    private readonly WadStore store;
    private readonly Dictionary<string, Frame> frames = new(StringComparer.Ordinal);
    private int generation = -1;

    public WadSprites(WadStore store) => this.store = store;

    private void Sync()
    {
        if (!store.EnsureLoaded() || generation == store.Generation) return;
        foreach (var frame in frames.Values) R.UnloadTexture(frame.Texture);
        frames.Clear();
        generation = store.Generation;
    }

    public bool TryPatch(string name, out Texture2D texture, out int width, out int height, out int left, out int top)
    {
        texture = default;
        width = height = left = top = 0;
        if (!TryGet(name, out texture, out _, out _)) return false;
        var frame = frames[name];
        width = frame.Width;
        height = frame.Height;
        left = frame.Left;
        top = frame.Top;
        return true;
    }

    public bool TryGet(string name, out Texture2D texture, out Vector2 size, out Vector2 origin) =>
        TryGet(name, false, out texture, out size, out origin);

    public bool TryGet(string name, bool flip, out Texture2D texture, out Vector2 size, out Vector2 origin)
    {
        texture = default;
        size = origin = default;
        Sync();
        if (store.File == null || store.Bytes == null || store.Palette == null)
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
        float left = flip ? frame.Width - frame.Left : frame.Left;
        origin = new Vector2(left, frame.Height - frame.Top) * DoomMap.Scale;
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
        return new Frame(texture, picture.Width, picture.Height, picture.Left, picture.Top, Overhang(picture), picture.Rgba);
    }

    // Doom origins sit a few pixels above the lowest opaque row, so those pixels
    // fall through the floor unless the billboard is raised by that overhang.
    private static int Overhang(DoomPicture picture)
    {
        int lowest = -1;
        for (int y = 0; y < picture.Height; y++)
        for (int x = 0; x < picture.Width; x++)
            if (picture.Rgba[(y * picture.Width + x) * 4 + 3] != 0)
                lowest = y;
        return Math.Max(0, lowest - picture.Top);
    }

    public float FloorLift(string name)
    {
        if (!frames.TryGetValue(name, out var frame) &&
            !(TryGet(name, out _, out _, out _) && frames.TryGetValue(name, out frame)))
            return 0;
        return frame.Overhang * DoomMap.Scale;
    }

    public bool Opaque(string name, bool flip, float u, float v)
    {
        if (!frames.TryGetValue(name, out var frame) &&
            !(TryGet(name, out _, out _, out _) && frames.TryGetValue(name, out frame)))
            return false;
        int x = Math.Clamp((int)(u * frame.Width), 0, frame.Width - 1);
        int y = Math.Clamp((int)(v * frame.Height), 0, frame.Height - 1);
        if (flip) x = frame.Width - 1 - x;
        return frame.Rgba[(y * frame.Width + x) * 4 + 3] != 0;
    }

    public void Dispose()
    {
        foreach (var frame in frames.Values) R.UnloadTexture(frame.Texture);
        frames.Clear();
    }
}

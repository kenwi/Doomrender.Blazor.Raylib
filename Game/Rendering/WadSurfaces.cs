using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class WadSurfaces : IDisposable
{
    private readonly record struct Surface(Texture2D Texture, int Width, int Height, bool Masked);
    private readonly WadStore store;
    private readonly Dictionary<string, Surface> surfaces = new(StringComparer.Ordinal);
    private int generation = -1;

    public WadSurfaces(WadStore store) => this.store = store;

    public bool TryGet(string? name, bool flat, out Texture2D texture, out int width, out int height, out bool masked)
    {
        texture = default;
        width = height = 0;
        masked = false;
        if (string.IsNullOrEmpty(name) || name == "-" || !store.EnsureLoaded()) return false;
        if (generation != store.Generation)
        {
            foreach (var cached in surfaces.Values) R.UnloadTexture(cached.Texture);
            surfaces.Clear();
            generation = store.Generation;
        }
        string key = (flat ? "F:" : "W:") + name;
        if (!surfaces.TryGetValue(key, out var surface))
        {
            try
            {
                var image = flat ? LoadFlat(name) : LoadWall(name);
                if (image == null) return false;
                surface = Upload(image);
                surfaces[key] = surface;
            }
            catch (InvalidDataException)
            {
                return false;
            }
        }
        texture = surface.Texture;
        width = surface.Width;
        height = surface.Height;
        masked = surface.Masked;
        return true;
    }

    private DoomSurface? LoadFlat(string name)
    {
        if (store.File == null || store.Bytes == null || store.Palette == null) return null;
        if (!DoomSprites.TryLump(store.File, name, out var lump)) return null;
        return DoomTextures.Flat(store.Bytes.AsSpan(lump.Position, lump.Size), store.Palette);
    }

    private DoomSurface? LoadWall(string name)
    {
        if (store.File == null || store.Bytes == null || store.Palette == null) return null;
        if (store.Walls.TryGetValue(name, out var def))
            return DoomTextures.Compose(def, store.File, store.Bytes, store.Palette);
        if (!DoomSprites.TryLump(store.File, name, out var lump)) return null;
        var picture = DoomPicture.Decode(store.Bytes.AsSpan(lump.Position, lump.Size), store.Palette);
        return new DoomSurface(picture.Width, picture.Height, picture.Rgba, true);
    }

    private static unsafe Surface Upload(DoomSurface image)
    {
        var gpu = R.GenImageColor(image.Width, image.Height, Color.Blank);
        var pixels = (Color*)gpu.Data;
        for (int i = 0; i < image.Width * image.Height; i++)
        {
            int o = i * 4;
            pixels[i] = new Color(image.Rgba[o], image.Rgba[o + 1], image.Rgba[o + 2], image.Rgba[o + 3]);
        }
        var texture = R.LoadTextureFromImage(gpu);
        R.UnloadImage(gpu);
        R.SetTextureFilter(texture, TextureFilter.Point);
        R.SetTextureWrap(texture, TextureWrap.Repeat);
        return new Surface(texture, image.Width, image.Height, image.Masked);
    }

    public void Dispose()
    {
        foreach (var surface in surfaces.Values) R.UnloadTexture(surface.Texture);
        surfaces.Clear();
    }
}

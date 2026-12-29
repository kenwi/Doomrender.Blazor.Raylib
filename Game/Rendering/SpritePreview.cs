using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal static class SpritePreview
{
    private static readonly WadStore store = new();
    private static readonly WadSprites sprites = new(store);

    public static void Draw(string? frame, Rectangle bounds)
    {
        R.DrawRectangleRec(bounds, new Color(14, 19, 25, 255));
        R.DrawRectangleLinesEx(bounds, 1, new Color(52, 66, 79, 255));
        if (string.IsNullOrEmpty(frame) || bounds.Width < 8 || bounds.Height < 8) return;
        if (!store.EnsureLoaded() || store.File == null) return;
        bool flip = false;
        string lump = frame;
        if (DoomSprites.TryRotation(store.File, frame, 1, out string resolved, out flip))
            lump = resolved;
        if (!sprites.TryGet(lump, flip, out var texture, out _, out _)) return;
        float pad = 12;
        float fit = Math.Min((bounds.Width - pad * 2) / texture.Width, (bounds.Height - pad * 2) / texture.Height);
        float scale = fit >= 1 ? MathF.Floor(fit) : fit;
        float width = texture.Width * scale, height = texture.Height * scale;
        var dest = new Rectangle(
            bounds.X + (bounds.Width - width) / 2,
            bounds.Y + (bounds.Height - height) / 2,
            width, height);
        var source = flip
            ? new Rectangle(texture.Width, 0, -texture.Width, texture.Height)
            : new Rectangle(0, 0, texture.Width, texture.Height);
        R.DrawTexturePro(texture, source, dest, Vector2.Zero, 0, Color.White);
    }
}

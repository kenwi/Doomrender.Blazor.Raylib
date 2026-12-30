using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed partial class SceneRenderer : IDisposable
{
    private readonly record struct Vertex(Vector3 Position, Vector2 UV, Color Original, Color Lit);
    private readonly record struct Batch(Mesh Mesh, int Palette, Texture2D Texture, Color[] Lit, bool Masked);
    private readonly List<Batch> batches = [];
    private readonly SectorLighting sectorLighting = new();
    private readonly SpriteCutout spriteCutout = new();
    private readonly DoorRenderer doors = new();
    private bool litColors;
    private static readonly float[] SpriteSizes = [1.35f,1.9f,4f,1.8f,2f,2.6f,2.2f,3.5f,1.9f,2.4f];
    private readonly Material[] materials = new Material[Palette.Materials.Length];
    private readonly Texture2D[] images = new Texture2D[SpriteSizes.Length];
    private readonly WadStore wadStore = new();
    private readonly WadSprites wadSprites;
    private readonly WadSurfaces wadSurfaces;
    private Material wadMaterial;
    private (Sprite Sprite, Color Lit, Sector? Lift, float Base)[] sprites = [];
    private readonly List<(Sprite Sprite, Color Lit, Sector? Lift, float Base, int Index, float Distance)> drawn = [];
    private bool floors;

    public SceneRenderer()
    {
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = R.LoadMaterialDefault();
            var texture = PixelArt.Surface(i);
            surfaceIds[i] = texture.Id;
            R.SetTextureWrap(texture, TextureWrap.Repeat);
            R.SetMaterialTexture(ref materials[i], MaterialMapIndex.Albedo, texture);
        }
        for (int i = 0; i < images.Length; i++) images[i] = PixelArt.Sprite(i);
        wadSprites = new(wadStore);
        wadSurfaces = new(wadStore);
        wadMaterial = R.LoadMaterialDefault();
    }

    private static Vector3 At(Vector2 p, float h) => new(p.X,h,p.Y);

    public void Rebuild(Level map)
    {
        Clear();
        floors = false;
        doors.Rebuild(map);
        var bounds = map.Sectors.Select(room =>
        {
            var corners = room.Loop.Select(i => map.Vertices[i]).ToArray();
            return (room, min: corners.Aggregate(Vector2.Min), max: corners.Aggregate(Vector2.Max));
        }).ToArray();
        TakeSprites(map, bounds);
        var groups = new Dictionary<string, (List<Vertex> Verts, int Palette, Texture2D Texture, bool Masked)>();
        List<Vertex> Group(string? texture, int material, bool flat)
        {
            if (texture != null && wadSurfaces.TryGet(texture, flat, out var gpu, out _, out _, out bool masked))
            {
                string key = (flat ? "F:" : masked ? "M:" : "W:") + texture;
                if (!groups.TryGetValue(key, out var group))
                    groups[key] = group = ([], -1, gpu, masked && !flat);
                return group.Verts;
            }
            string palette = "P:" + material;
            if (!groups.TryGetValue(palette, out var fallback))
                groups[palette] = fallback = ([], material, default, false);
            return fallback.Verts;
        }

        foreach (var s in map.Sectors)
        {
            var tint = SectorLighting.Tint(s.Light);
            var floor = s.Lift == null ? Group(s.FloorTexture, s.FloorMaterial, true) : new List<Vertex>();
            var ceiling = s.Door == null ? null : new List<Vertex>();
            var floorShift = new Vector2(s.FloorOffsetX,s.FloorOffsetY);
            var ceilingShift = new Vector2(s.CeilingOffsetX,s.CeilingOffsetY);
            Vertex Floor(Vector2 p) => new(At(p,s.Floor), FlatUv(p, floorShift, s.FloorTexture),
                s.Sky ? Color.White : new Color(177,174,183,255), tint);
            Vertex Ceiling(Vector2 p) => new(At(p,s.Ceiling), FlatUv(p, ceilingShift, s.CeilingTexture),
                new Color(120,129,149,255), tint);
            foreach (var (a,b,c) in Geometry.Triangles(map,s))
            {
                floor.AddRange([Floor(a),Floor(c),Floor(b)]);
                if (!s.Sky && s.Door == null) Group(s.CeilingTexture, s.CeilingMaterial, true).AddRange([Ceiling(a),Ceiling(b),Ceiling(c)]);
                else if (!s.Sky) ceiling!.AddRange([Ceiling(a),Ceiling(b),Ceiling(c)]);
            }

            if (s.Lift != null) liftFloors.Add((s,floor));
            if (s.Door != null && !s.Sky) doorCeilings.Add((s,ceiling!));
        }
        foreach (var geometry in WallSides.All(map))
        {
            var paint = Faces.WallPaint(geometry.Room, geometry.Edge);
            var side = new WallSide(map, geometry.A, geometry.B, geometry.Room, geometry.Neighbor,
                geometry.Window, geometry.Frame, paint);
            if (geometry.Room.Lift != null || geometry.Neighbor?.Lift != null ||
                geometry.Room.Door != null || geometry.Neighbor?.Door != null) liftWalls.Add(side);
            else side.Emit(this, (texture, material) => Group(texture, material, false));
        }
        foreach (var group in groups.Values)
            if (group.Verts.Count > 0)
                batches.Add(new Batch(Upload(group.Verts), group.Palette, group.Texture,
                    group.Verts.Select(v => v.Lit).ToArray(), group.Masked));
    }

    private Vector2 FlatUv(Vector2 p, Vector2 shift, string? texture)
    {
        var q = p + shift;
        if (texture != null && wadSurfaces.TryGet(texture, true, out _, out int width, out int height, out _))
            return new Vector2(q.X * 32f / width, q.Y * 32f / height);
        return q / 2;
    }

    private readonly record struct WallSide(Level Map, Vector2 A, Vector2 B, Sector Room, Sector? Neighbor,
        Window? Window, WindowFrame Frame, WallFace Paint)
    {
        public void Emit(SceneRenderer renderer, Func<string?, int, List<Vertex>> batch)
        {
            foreach (var span in WallSpans.For(Room, Neighbor, Window))
            {
                string? texture = WallTexture(Paint, span, Room, Neighbor, Window);
                var target = batch(texture, Paint.Material);
                if (Frame.Depth != 0 && ReferenceEquals(Frame.Side, Room))
                    renderer.WindowWall(target, A, B, Frame.Offset, span, Room, Paint, texture,
                        span.Top == Window!.Sill, SectorLighting.Tint(Room.Light), Map);
                else renderer.Wall(target, A, B, span, Room, Paint, texture, Map);
            }
        }
    }

    private static string? WallTexture(WallFace paint, WallSpan span, Sector room, Sector? neighbor, Window? window)
    {
        if (neighbor == null && window == null) return paint.Middle ?? room.WallTexture;
        float sill = window?.Sill ?? neighbor!.Floor;
        float lintel = window?.Lintel ?? (neighbor!.Sky ? room.Ceiling : neighbor.Ceiling);
        if (span.Top <= sill + 0.0001f) return paint.Lower ?? paint.Middle ?? room.WallTexture;
        if (span.Bottom >= lintel - 0.0001f) return paint.Upper ?? paint.Middle ?? room.WallTexture;
        return paint.Middle ?? room.WallTexture;
    }

    private void WindowWall(List<Vertex> batch, Vector2 a, Vector2 b, Vector2 offset,
        WallSpan span, Sector sector, WallFace paint, string? texture, bool sill, Color tint, Level map)
    {
        var c = b + offset;
        var d = a + offset;
        Wall(batch,d,c,span,sector,paint,texture,map);
        Wall(batch,a,d,span,sector,paint,texture,map);
        Wall(batch,c,b,span,sector,paint,texture,map);

        // The sill faces up, the underside of the lintel faces down.
        float height = sill ? span.Top : span.Bottom;
        var shade = sill ? new Color(177,174,183,255) : new Color(120,129,149,255);
        var shift = sill ? new Vector2(sector.FloorOffsetX,sector.FloorOffsetY)
            : new Vector2(sector.CeilingOffsetX,sector.CeilingOffsetY);
        string? flat = sill ? sector.FloorTexture : sector.CeilingTexture;
        Vertex Cap(Vector2 p) => new(At(p,height), FlatUv(p, shift, flat), shade, tint);
        if (sill) batch.AddRange([Cap(a),Cap(d),Cap(c),Cap(a),Cap(c),Cap(b)]);
        else batch.AddRange([Cap(a),Cap(b),Cap(c),Cap(a),Cap(c),Cap(d)]);
    }

    private void Wall(List<Vertex> batch, Vector2 a, Vector2 b, WallSpan span, Sector sector,
        WallFace paint, string? texture, Level map)
    {
        var length = Vector2.Distance(a,b);
        int value = (sector.Sky ? 215 : 161) + (int)(38*MathF.Abs(a.X-b.X)/length);
        var light = new Color(value,value,value,255);
        float axis = MathF.Abs(a.X-b.X)/length;
        var tint = SectorLighting.Tint(sector.Light, .875f + .25f*axis*axis);
        int width = 64, height = 64;
        bool wad = texture != null && wadSurfaces.TryGet(texture, false, out _, out width, out height, out _);
        Vertex Corner(Vector2 p, float h)
        {
            float u, v;
            if (wad)
            {
                float dist = paint.Anchor >= 0 && (uint)paint.Anchor < map.Vertices.Count
                    ? Vector2.Distance(map.Vertices[paint.Anchor], p)
                    : p == a ? 0 : length;
                u = (dist + paint.OffsetX) * 32f / width;
                v = ((span.Top - h) + paint.OffsetY) * 32f / height;
            }
            else
            {
                u = ((p == a ? 0 : length) + paint.OffsetX) / 2;
                v = (-h + paint.OffsetY) / 2;
            }
            return new(At(p,h), new Vector2(u,v), light, tint);
        }
        var lo = Corner(a,span.Bottom);
        var hi = Corner(a,span.Top);
        var endLo = Corner(b,span.Bottom);
        var endHi = Corner(b,span.Top);
        batch.AddRange([lo,endLo,endHi,lo,endHi,hi]);
    }

    private static unsafe Mesh Upload(List<Vertex> vertices)
    {
        var mesh = new Mesh(vertices.Count,vertices.Count/3);
        mesh.AllocVertices();
        mesh.AllocTexCoords();
        mesh.AllocColors();
        for (int i = 0; i < vertices.Count; i++)
        {
            ((Vector3*)mesh.Vertices)[i] = vertices[i].Position;
            ((Vector2*)mesh.TexCoords)[i] = vertices[i].UV;
            ((Color*)mesh.Colors)[i] = vertices[i].Original;
        }
        R.UploadMesh(ref mesh,false);
        return mesh;
    }

    private unsafe void SetColors(bool lighting)
    {
        if (litColors == lighting) return;
        // Keep the original CPU mesh intact. Only switch the color VBO on toggles.
        const int colorBuffer = 3;
        foreach (var batch in batches)
        {
            ReadOnlySpan<Color> colors = lighting ? batch.Lit : new ReadOnlySpan<Color>(batch.Mesh.Colors, batch.Lit.Length);
            R.UpdateMeshBuffer<Color>(batch.Mesh,colorBuffer,colors,0);
        }
        litColors = lighting;
    }

    public void FollowFloors(Level map)
    {
        floors = true;
        TakeSprites(map, null);
    }

    public void Adopt(Level map)
    {
        if (sprites.Length == map.Sprites.Count) return;
        // Shots and blood add sprites during play. Keep the sprites already placed
        // and only resolve the new ones, instead of rescanning the whole map.
        if (sprites.Length > map.Sprites.Count)
        {
            TakeSprites(map, null);
            return;
        }
        var grown = new (Sprite Sprite, Color Lit, Sector? Lift, float Base)[map.Sprites.Count];
        sprites.CopyTo(grown, 0);
        var bounds = Bounds(map);
        for (int i = sprites.Length; i < grown.Length; i++)
            grown[i] = Place(map, map.Sprites[i], bounds);
        sprites = grown;
    }

    private void TakeSprites(Level map, (Sector room, Vector2 min, Vector2 max)[]? bounds)
    {
        bounds ??= Bounds(map);
        sprites = new (Sprite Sprite, Color Lit, Sector? Lift, float Base)[map.Sprites.Count];
        for (int i = 0; i < sprites.Length; i++)
            sprites[i] = Place(map, map.Sprites[i], bounds);
    }

    private static (Sector room, Vector2 min, Vector2 max)[] Bounds(Level map) =>
        map.Sectors.Select(room =>
        {
            var corners = room.Loop.Select(i => map.Vertices[i]).ToArray();
            return (room, min: corners.Aggregate(Vector2.Min), max: corners.Aggregate(Vector2.Max));
        }).ToArray();

    private (Sprite Sprite, Color Lit, Sector? Lift, float Base) Place(
        Level map, Sprite sprite, (Sector room, Vector2 min, Vector2 max)[] bounds)
    {
        var p = sprite.Position;
        var room = bounds.FirstOrDefault(b => p.X >= b.min.X && p.X <= b.max.X &&
            p.Y >= b.min.Y && p.Y <= b.max.Y && Geometry.Contains(map, b.room, p)).room;
        return (sprite, SectorLighting.Tint(room?.Light ?? 192),
            floors || room?.Lift == null ? null : room, room?.Floor ?? sprite.Elevation);
    }

    public void Draw(Camera3D camera, bool lighting = false, IReadOnlyDictionary<Edge,DoorMotion>? motion = null,
        FaceId? selected = null, Level? map = null, int? sprite = null, int? liveSprite = null, string? liveFrame = null,
        Sprite? ghost = null)
    {
        lighting = lighting && sectorLighting.EnsureLoaded(materials[0].Shader);
        SetColors(lighting);
        R.ClearBackground(new Color(98,139,161,255));
        R.DrawRectangleGradientV(0,0,R.GetRenderWidth(),R.GetRenderHeight(),
            new Color(57,93,133,255),new Color(255,192,133,255));
        R.BeginMode3D(camera);
        DrawBatches(lighting, masked: false);
        SpriteBillboard.Axes(camera, out var right, out _);
        if (lighting) R.BeginShaderMode(sectorLighting.Shader);
        DrawLifts(lighting);
        doors.Draw(motion,lighting);
        bool cutout = !lighting && spriteCutout.EnsureLoaded(materials[0].Shader);
        if (cutout) R.BeginShaderMode(spriteCutout.Shader);
        DrawBatches(lighting, masked: true);
        drawn.Clear();
        for (int i = 0; i < sprites.Length; i++)
        {
            var placed = sprites[i].Sprite;
            if (placed.Hidden || Exploding(placed)) continue;
            drawn.Add((placed, sprites[i].Lit, sprites[i].Lift, sprites[i].Base, i,
                Vector3.DistanceSquared(camera.Position, At(placed.Position, placed.Elevation))));
        }
        drawn.Sort((a, b) => b.Distance.CompareTo(a.Distance));
        foreach (var (placed, tint, lift, origin, index, _) in drawn)
        {
            var shown = liveSprite == index && liveFrame != null ? placed with { Frame = liveFrame } : placed;
            if (!Resolve(camera, right, shown, lift, origin, out var texture, out var size,
                    out var billboardOrigin, out bool flip, out _, out var anchor))
                continue;
            var source = flip
                ? new Rectangle(texture.Width, 0, -texture.Width, texture.Height)
                : new Rectangle(0, 0, texture.Width, texture.Height);
            R.DrawBillboardPro(camera,texture,source,anchor,camera.Up,size,billboardOrigin,0,lighting ? tint : Color.White);
        }
        if (ghost != null)
        {
            var room = map?.Sectors.FirstOrDefault(s => Geometry.Contains(map, s, ghost.Position));
            float floor = room?.Floor ?? ghost.Elevation;
            var tint = SectorLighting.Tint(room?.Light ?? 192);
            if (Resolve(camera, right, ghost, room, floor, out var texture, out var size,
                    out var billboardOrigin, out bool flip, out _, out var anchor))
            {
                var source = flip
                    ? new Rectangle(texture.Width, 0, -texture.Width, texture.Height)
                    : new Rectangle(0, 0, texture.Width, texture.Height);
                R.DrawBillboardPro(camera,texture,source,anchor,camera.Up,size,billboardOrigin,0,lighting ? tint : Color.White);
            }
        }
        if (lighting || cutout) R.EndShaderMode();
        DrawExplosions(camera, right);
        if (selected is { } face && map != null) FacePicker.Draw(map, face);
        if (sprite is { } selectedIndex) DrawSprite(camera, right, selectedIndex, liveSprite, liveFrame);
        R.EndMode3D();
    }

    // Doom draws the weapon in a 320x200 view. Scale that view to the window height
    // and keep it centered so the patch offsets stay in the original screen space.
    public void DrawWeapon(string frame, string? flash, float sy)
    {
        float scale = R.GetScreenHeight() / 200f;
        float originX = (R.GetScreenWidth() - 320f * scale) * 0.5f;
        DrawPatch(frame, sy, scale, originX);
        if (flash != null) DrawPatch(flash, sy, scale, originX);
    }

    private void DrawPatch(string name, float sy, float scale, float originX)
    {
        if (!wadSprites.TryPatch(name, out var texture, out int width, out int height, out int left, out int top))
            return;
        var dest = new Rectangle(originX + (1 - left) * scale, (sy - top) * scale, width * scale, height * scale);
        R.DrawTexturePro(texture, new Rectangle(0, 0, width, height), dest, Vector2.Zero, 0, Color.White);
    }

    public int PickSprite(Level map, Camera3D camera, Ray ray, out float distance,
        int? liveSprite = null, string? liveFrame = null)
    {
        distance = float.PositiveInfinity;
        if (sprites.Length != map.Sprites.Count) return -1;
        SpriteBillboard.Axes(camera, out var right, out var up);
        int best = -1;
        for (int i = 0; i < sprites.Length; i++)
        {
            var (placed, _, lift, origin) = sprites[i];
            if (placed.Hidden) continue;
            if (liveSprite == i && liveFrame != null) placed = placed with { Frame = liveFrame };
            if (!Resolve(camera, right, placed, lift, origin, out _, out var size, out var billboardOrigin,
                    out bool flip, out string? lump, out var anchor))
                continue;
            if (!SpriteBillboard.Hit(ray, anchor, right, up, size, billboardOrigin, out float hit, out float u, out float v) ||
                hit >= distance)
                continue;
            if (lump != null && !wadSprites.Opaque(lump, flip, u, v)) continue;
            distance = hit;
            best = i;
        }
        return best;
    }

    private bool Resolve(Camera3D camera, Vector3 right, Sprite sprite, Sector? lift, float floor,
        out Texture2D texture, out Vector2 size, out Vector2 origin, out bool flip, out string? lump, out Vector3 anchor)
    {
        texture = default;
        size = origin = default;
        flip = false;
        lump = sprite.Frame;
        anchor = default;
        if (!string.IsNullOrEmpty(sprite.Frame) && wadStore.EnsureLoaded() && wadStore.File != null)
        {
            float view = MathF.Atan2(sprite.Position.Y - camera.Position.Z, sprite.Position.X - camera.Position.X);
            int rotation = DoomSprites.Rotation(sprite.Angle, view);
            if (DoomSprites.TryRotation(wadStore.File, sprite.Frame, rotation, out string resolved, out flip))
                lump = resolved;
        }
        bool wadSprite = !string.IsNullOrEmpty(lump) &&
            wadSprites.TryGet(lump, flip, out texture, out size, out origin);
        if (!wadSprite)
        {
            lump = null;
            if ((uint)sprite.Image >= images.Length) return false;
            texture = images[sprite.Image];
            float side = SpriteSizes[sprite.Image];
            size = new Vector2(side);
            origin = new Vector2(side/2, 0);
        }
        anchor = At(sprite.Position, sprite.Elevation + ((lift?.Floor ?? floor) - floor))
            + right * sprite.OffsetX + camera.Up * sprite.OffsetY;
        // Loose shots, puffs, and blasts store the flight or impact point.
        // Drawing them from the sprite feet puts the graphic above that point.
        if (Exploding(sprite) || sprite.Loose)
            origin = size / 2;
        else if (wadSprite && lump != null)
            anchor.Y += wadSprites.FloorLift(lump);
        return true;
    }

    private static bool Exploding(Sprite sprite)
    {
        if (sprite.Family is "PLSE" or "BFE1" or "BFE2" or "PUFF" or "BLUD") return true;
        if (sprite.Frame is not { Length: >= 5 }) return false;
        char frame = sprite.Frame[4];
        if (sprite.Family == "MISL") return frame is 'B' or 'C' or 'D';
        return sprite.Family is "BAL1" or "BAL2" or "BAL7" && frame is 'C' or 'D' or 'E';
    }

    private void DrawBlast(Sprite sprite, Camera3D camera, Vector3 right, Vector3 up)
    {
        if (string.IsNullOrEmpty(sprite.Frame) ||
            !wadSprites.TryGet(sprite.Frame, out var texture, out var size, out _))
            return;
        var center = At(sprite.Position, sprite.Elevation);
        var normal = sprite.BlastNormal;
        float distance = Vector3.Dot(camera.Position - center, normal);
        // Keep the billboard's screen shape. Slide only the penetrating vertices
        // along their view rays to just in front of the impact plane. Subdivision
        // limits texture distortion where the depth changes at a grazing angle.
        const int divisions = 16;
        void Corner(int x, int y)
        {
            float u = (float)x / divisions, v = (float)y / divisions;
            var offset = right * ((u - .5f) * size.X) + up * ((.5f - v) * size.Y);
            var point = center + offset;
            float side = Vector3.Dot(offset, normal);
            if (distance > 0 && side < .005f * distance)
                point = Vector3.Lerp(camera.Position, point, .995f * distance / (distance - side));
            Rlgl.TexCoord2f(u, v);
            Rlgl.Vertex3f(point.X, point.Y, point.Z);
        }

        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin((int)DrawMode.Quads);
        Rlgl.Color4ub(255, 255, 255, 255);
        for (int y = 0; y < divisions; y++)
        for (int x = 0; x < divisions; x++)
        {
            Corner(x, y + 1);
            Corner(x + 1, y + 1);
            Corner(x + 1, y);
            Corner(x, y);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    private void DrawExplosions(Camera3D camera, Vector3 right)
    {
        var up = Vector3.Normalize(Vector3.Cross(right, camera.Target - camera.Position));
        bool started = false;
        foreach (var (placed, _, lift, origin) in sprites)
        {
            if (placed.Hidden || !Exploding(placed)) continue;
            if (!started && spriteCutout.EnsureLoaded(materials[0].Shader))
            {
                R.BeginShaderMode(spriteCutout.Shader);
                started = true;
            }
            if (placed.BlastNormal.LengthSquared() > 0.5f)
            {
                DrawBlast(placed, camera, right, up);
                continue;
            }
            if (!Resolve(camera, right, placed, lift, origin, out var texture, out var size,
                    out var billboardOrigin, out bool flip, out _, out var anchor))
                continue;
            var source = flip
                ? new Rectangle(texture.Width, 0, -texture.Width, texture.Height)
                : new Rectangle(0, 0, texture.Width, texture.Height);
            R.DrawBillboardPro(camera, texture, source, anchor, up, size, billboardOrigin, 0, Color.White);
        }
        if (started) R.EndShaderMode();
    }

    private void DrawSprite(Camera3D camera, Vector3 right, int index, int? liveSprite, string? liveFrame)
    {
        if ((uint)index >= (uint)sprites.Length) return;
        var (placed, _, lift, origin) = sprites[index];
        if (liveSprite == index && liveFrame != null) placed = placed with { Frame = liveFrame };
        if (!Resolve(camera, right, placed, lift, origin, out _, out var size, out var billboardOrigin,
                out _, out _, out var anchor))
            return;
        SpriteBillboard.Axes(camera, out _, out var up);
        SpriteBillboard.Corners(anchor, right, up, size, billboardOrigin,
            out var bl, out var br, out var tl, out var tr);
        var color = new Color(255, 183, 78, 255);
        void Line(Vector3 a, Vector3 b) => R.DrawCylinderEx(a, b, 0.03f, 0.03f, 6, color);
        Line(bl, br);
        Line(br, tr);
        Line(tr, tl);
        Line(tl, bl);
    }

    private void DrawBatches(bool lighting, bool masked)
    {
        foreach (var batch in batches)
        {
            if (batch.Masked != masked) continue;
            Material material;
            if (batch.Palette >= 0) material = materials[batch.Palette];
            else
            {
                material = wadMaterial;
                R.SetMaterialTexture(ref material, MaterialMapIndex.Albedo, batch.Texture);
                wadMaterial = material;
            }
            if (lighting) material.Shader = sectorLighting.Shader;
            else if (masked) material.Shader = spriteCutout.Shader;
            R.DrawMesh(batch.Mesh, material, Matrix4x4.Identity);
        }
    }

    private void Clear()
    {
        foreach (var batch in batches) R.UnloadMesh(batch.Mesh);
        batches.Clear();
        liftFloors.Clear();
        doorCeilings.Clear();
        liftWalls.Clear();
        litColors = false;
    }

    public void Dispose()
    {
        Clear();
        doors.Dispose();
        sectorLighting.Dispose();
        spriteCutout.Dispose();
        foreach (var material in materials) R.UnloadMaterial(material);
        R.UnloadMaterial(wadMaterial);
        foreach (var texture in images) R.UnloadTexture(texture);
        wadSprites.Dispose();
        wadSurfaces.Dispose();
    }
}

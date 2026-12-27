using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed partial class SceneRenderer : IDisposable
{
    private readonly record struct Vertex(Vector3 Position, Vector2 UV, Color Original, Color Lit);
    private readonly List<(Mesh Mesh, int Index, Color[] Lit)> batches = [];
    private readonly SectorLighting sectorLighting = new();
    private readonly DoorRenderer doors = new();
    private bool litColors;
    private static readonly float[] SpriteSizes = [1.35f,1.9f,4f,1.8f,2f,2.6f,2.2f,3.5f,1.9f,2.4f];
    private readonly Material[] materials = new Material[Palette.Materials.Length];
    private readonly Texture2D[] images = new Texture2D[SpriteSizes.Length];
    private (Sprite Sprite, Color Lit, Sector? Lift, float Base)[] sprites = [];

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
    }

    private static Vector3 At(Vector2 p, float h) => new(p.X,h,p.Y);

    public void Rebuild(Level map)
    {
        Clear();
        doors.Rebuild(map);
        var bounds = map.Sectors.Select(room =>
        {
            var corners = room.Loop.Select(i => map.Vertices[i]).ToArray();
            return (room, min: corners.Aggregate(Vector2.Min), max: corners.Aggregate(Vector2.Max));
        }).ToArray();
        sprites = map.Sprites.Select(sprite =>
        {
            var p = sprite.Position;
            var room = bounds.FirstOrDefault(b => p.X >= b.min.X && p.X <= b.max.X &&
                p.Y >= b.min.Y && p.Y <= b.max.Y && Geometry.Contains(map,b.room,p)).room;
            return (sprite with { }, SectorLighting.Tint(room?.Light ?? 192),
                room?.Lift != null ? room : null, room?.Floor ?? 0);
        }).ToArray();
        var groups = new List<Vertex>[materials.Length];
        for (int i = 0; i < groups.Length; i++) groups[i] = [];
        var owners = map.Sectors.SelectMany(s => s.Edges.Select(e => (Edge:e, Room:s)))
            .ToLookup(pair => pair.Edge, pair => pair.Room);
        var windows = map.Windows.ToDictionary(w => w.Edge);
        var frames = map.Windows.ToDictionary(w => w.Edge, w => WindowFrame.Resolve(map,w));
        foreach (var s in map.Sectors)
        {
            var tint = SectorLighting.Tint(s.Light);
            var floor = s.Lift == null ? groups[s.FloorMaterial] : new List<Vertex>();
            Vertex Floor(Vector2 p) => new(At(p,s.Floor),p/2,s.Sky ? Color.White : new Color(177,174,183,255),tint);
            Vertex Ceiling(Vector2 p) => new(At(p,s.Ceiling),p/2,new Color(120,129,149,255),tint);
            foreach (var (a,b,c) in Geometry.Triangles(map,s))
            {
                floor.AddRange([Floor(a),Floor(c),Floor(b)]);
                if (!s.Sky) groups[s.CeilingMaterial].AddRange([Ceiling(a),Ceiling(b),Ceiling(c)]);
            }

            if (s.Lift != null) liftFloors.Add((s,floor));
            var loop = s.Loop.Select(i => map.Vertices[i]).ToArray();
            double area = 0;
            for (int i = 0; i < loop.Length; i++)
                area += (double)loop[i].X*(loop[(i+1)%loop.Length].Y-loop[(i+loop.Length-1)%loop.Length].Y);
            int k = 0;
            foreach (var edge in s.Edges)
            {
                var a = loop[k++];
                var b = loop[k%loop.Length];
                if (area < 0) (a,b) = (b,a);
                var neighbor = owners[edge].FirstOrDefault(other => other != s);
                var window = windows.GetValueOrDefault(edge);
                var frame = frames.GetValueOrDefault(edge);
                var side = new WallSide(a,b,s,neighbor,window,frame);
                if (s.Lift != null || neighbor?.Lift != null) liftWalls.Add(side);
                else side.Emit(groups[s.WallMaterial]);
            }
        }
        for (int i = 0; i < groups.Length; i++)
            if (groups[i].Count > 0) batches.Add((Upload(groups[i]),i,groups[i].Select(v => v.Lit).ToArray()));
    }

    private readonly record struct WallSide(Vector2 A, Vector2 B, Sector Room, Sector? Neighbor,
        Window? Window, WindowFrame Frame)
    {
        public void Emit(List<Vertex> batch)
        {
            foreach (var span in WallSpans.For(Room,Neighbor,Window))
            {
                if (Frame.Depth != 0 && ReferenceEquals(Frame.Side,Room))
                    WindowWall(batch,A,B,Frame.Offset,span,Room,span.Top == Window!.Sill,SectorLighting.Tint(Room.Light));
                else Wall(batch,A,B,span,Room);
            }
        }
    }

    private static void WindowWall(List<Vertex> batch, Vector2 a, Vector2 b, Vector2 offset,
        WallSpan span, Sector sector, bool sill, Color tint)
    {
        var c = b + offset;
        var d = a + offset;
        Wall(batch,d,c,span,sector);
        Wall(batch,a,d,span,sector);
        Wall(batch,c,b,span,sector);

        // The sill faces up, the underside of the lintel faces down.
        float height = sill ? span.Top : span.Bottom;
        var shade = sill ? new Color(177,174,183,255) : new Color(120,129,149,255);
        Vertex Cap(Vector2 p) => new(At(p,height),p/2,shade,tint);
        if (sill) batch.AddRange([Cap(a),Cap(d),Cap(c),Cap(a),Cap(c),Cap(b)]);
        else batch.AddRange([Cap(a),Cap(b),Cap(c),Cap(a),Cap(c),Cap(d)]);
    }

    private static void Wall(List<Vertex> batch, Vector2 a, Vector2 b, WallSpan span, Sector sector)
    {
        var length = Vector2.Distance(a,b);
        int value = (sector.Sky ? 215 : 161) + (int)(38*MathF.Abs(a.X-b.X)/length);
        var light = new Color(value,value,value,255);
        float axis = MathF.Abs(a.X-b.X)/length;
        var tint = SectorLighting.Tint(sector.Light, .875f + .25f*axis*axis);
        Vertex Corner(Vector2 p, float h) => new(At(p,h),new Vector2(p == a ? 0 : length/2,-h/2),light,tint);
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
        foreach (var (mesh, _, lit) in batches)
        {
            ReadOnlySpan<Color> colors = lighting ? lit : new ReadOnlySpan<Color>(mesh.Colors,lit.Length);
            R.UpdateMeshBuffer<Color>(mesh,colorBuffer,colors,0);
        }
        litColors = lighting;
    }

    public void Draw(Camera3D camera, bool lighting = false, IReadOnlyDictionary<Edge,DoorMotion>? motion = null)
    {
        lighting = lighting && sectorLighting.EnsureLoaded(materials[0].Shader);
        SetColors(lighting);
        R.ClearBackground(new Color(98,139,161,255));
        R.DrawRectangleGradientV(0,0,R.GetRenderWidth(),R.GetRenderHeight(),
            new Color(57,93,133,255),new Color(255,192,133,255));
        R.BeginMode3D(camera);
        foreach (var batch in batches)
        {
            // Assign the shared shader only to a temporary material copy.
            var material = materials[batch.Index];
            if (lighting) material.Shader = sectorLighting.Shader;
            R.DrawMesh(batch.Mesh,material,Matrix4x4.Identity);
        }
        var right = Vector3.Normalize(Vector3.Cross(camera.Target-camera.Position,camera.Up));
        if (lighting) R.BeginShaderMode(sectorLighting.Shader);
        DrawLifts(lighting);
        doors.Draw(motion,lighting);
        foreach (var (sprite,tint,lift,origin) in sprites.OrderByDescending(s =>
            Vector3.DistanceSquared(camera.Position,At(s.Sprite.Position,s.Sprite.Elevation))))
        {
            var texture = images[sprite.Image];
            float size = SpriteSizes[sprite.Image];
            var anchor = At(sprite.Position,sprite.Elevation + ((lift?.Floor ?? origin) - origin))
                + right*sprite.OffsetX + camera.Up*sprite.OffsetY;
            R.DrawBillboardPro(camera,texture,new Rectangle(0,0,texture.Width,texture.Height),
                anchor,camera.Up,new Vector2(size),new Vector2(size/2,0),0,lighting ? tint : Color.White);
        }
        if (lighting) R.EndShaderMode();
        R.EndMode3D();
    }

    private void Clear()
    {
        foreach (var batch in batches) R.UnloadMesh(batch.Mesh);
        batches.Clear();
        liftFloors.Clear();
        liftWalls.Clear();
        litColors = false;
    }

    public void Dispose()
    {
        Clear();
        doors.Dispose();
        sectorLighting.Dispose();
        foreach (var material in materials) R.UnloadMaterial(material);
        foreach (var texture in images) R.UnloadTexture(texture);
    }
}

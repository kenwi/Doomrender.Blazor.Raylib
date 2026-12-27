using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class SceneRenderer : IDisposable
{
    private readonly record struct Vertex(Vector3 Position, Vector2 UV, Color Light);
    private readonly List<(Mesh Mesh, int Index)> batches = [];
    private readonly Material[] materials = new Material[4];
    private readonly Texture2D[] images = new Texture2D[3];
    private Sprite[] sprites = [];

    public SceneRenderer()
    {
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = R.LoadMaterialDefault();
            var texture = PixelArt.Surface(i);
            R.SetTextureWrap(texture, TextureWrap.Repeat);
            R.SetMaterialTexture(ref materials[i], MaterialMapIndex.Albedo, texture);
        }
        for (int i = 0; i < images.Length; i++) images[i] = PixelArt.Sprite(i);
    }

    private static Vector3 At(Vector2 p, float h) => new(p.X,h,p.Y);

    public void Rebuild(Level map)
    {
        Clear();
        sprites = map.Sprites.Select(s => s with { }).ToArray();
        List<Vertex>[] groups = [[],[],[],[]];
        var owners = map.Sectors.SelectMany(s => s.Edges.Select(e => (Edge:e, Room:s)))
            .ToLookup(pair => pair.Edge, pair => pair.Room);
        var windows = map.Windows.ToDictionary(w => w.Edge);
        foreach (var s in map.Sectors)
        {
            Vertex Floor(Vector2 p) => new(At(p,s.Floor),p/2,s.Sky ? Color.White : new Color(177,174,183,255));
            Vertex Ceiling(Vector2 p) => new(At(p,s.Ceiling),p/2,new Color(120,129,149,255));
            foreach (var (a,b,c) in Geometry.Triangles(map,s))
            {
                groups[s.FloorMaterial].AddRange([Floor(a),Floor(c),Floor(b)]);
                if (!s.Sky) groups[s.CeilingMaterial].AddRange([Ceiling(a),Ceiling(b),Ceiling(c)]);
            }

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
                foreach (var span in WallSpans.For(s,neighbor,windows.GetValueOrDefault(edge)))
                    Wall(groups[s.WallMaterial],a,b,span,s.Sky);
            }
        }
        for (int i = 0; i < groups.Length; i++)
            if (groups[i].Count > 0) batches.Add((Upload(groups[i]),i));
    }

    private static void Wall(List<Vertex> batch, Vector2 a, Vector2 b, WallSpan span, bool sky)
    {
        var length = Vector2.Distance(a,b);
        int value = (sky ? 215 : 161) + (int)(38*MathF.Abs(a.X-b.X)/length);
        var light = new Color(value,value,value,255);
        Vertex Corner(Vector2 p, float h) => new(At(p,h),new Vector2(p == a ? 0 : length/2,-h/2),light);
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
            ((Color*)mesh.Colors)[i] = vertices[i].Light;
        }
        R.UploadMesh(ref mesh,false);
        return mesh;
    }

    public void Draw(Camera3D camera)
    {
        R.ClearBackground(new Color(98,139,161,255));
        R.DrawRectangleGradientV(0,0,R.GetScreenWidth(),R.GetScreenHeight(),
            new Color(57,93,133,255),new Color(255,192,133,255));
        R.BeginMode3D(camera);
        foreach (var batch in batches) R.DrawMesh(batch.Mesh,materials[batch.Index],Matrix4x4.Identity);
        var right = Vector3.Normalize(Vector3.Cross(camera.Target-camera.Position,camera.Up));
        foreach (var sprite in sprites.OrderByDescending(s =>
            Vector3.DistanceSquared(camera.Position,At(s.Position,s.Elevation))))
        {
            var texture = images[sprite.Image];
            float size = sprite.Image switch { 0 => 1.35f, 1 => 1.9f, _ => 4f };
            var anchor = At(sprite.Position,sprite.Elevation)
                + right*sprite.OffsetX + camera.Up*sprite.OffsetY;
            R.DrawBillboardPro(camera,texture,new Rectangle(0,0,texture.Width,texture.Height),
                anchor,camera.Up,new Vector2(size),new Vector2(size/2,0),0,Color.White);
        }
        R.EndMode3D();
    }

    private void Clear()
    {
        foreach (var batch in batches) R.UnloadMesh(batch.Mesh);
        batches.Clear();
    }

    public void Dispose()
    {
        Clear();
        foreach (var material in materials) R.UnloadMaterial(material);
        foreach (var texture in images) R.UnloadTexture(texture);
    }
}

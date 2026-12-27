using System.Numerics;
using Raylib_cs;

namespace Doomrender;

internal sealed class DoorRenderer : IDisposable
{
    private readonly record struct Frame(Edge Edge, Vector2 A, Vector2 B, Vector2 Half,
        Sector First, Sector Second, float Ceiling, int Light);
    private readonly List<Frame> frames = [];
    private readonly Texture2D texture = PixelArt.DoorPanel();

    public void Rebuild(Level map)
    {
        frames.Clear();
        foreach (var door in map.Doors)
        {
            var rooms = map.Owners(door.Edge).ToArray();
            frames.Add(new(door.Edge,map.Vertices[door.A],map.Vertices[door.B],door.HalfDepth(map),
                rooms[0],rooms[1],rooms.Min(s => s.Ceiling),rooms.Max(s => s.Light)));
        }
    }

    public void Draw(IReadOnlyDictionary<Edge,DoorMotion>? motion, bool lighting)
    {
        if (frames.Count == 0) return;
        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin((int)DrawMode.Quads);
        foreach (var frame in frames)
        {
            float open = motion?.GetValueOrDefault(frame.Edge)?.Open ?? 0;
            float floor = Math.Max(frame.First.Floor,frame.Second.Floor);
            if (open >= 1 || floor >= frame.Ceiling) continue;
            float middle = (floor + frame.Ceiling) / 2;
            float travel = open * (middle - floor);
            int light = lighting ? frame.Light : 220;
            Panel(frame,floor,middle-travel,open,1,light);
            Panel(frame,middle+travel,frame.Ceiling,1,open,light);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    // Clip the texture at the floor and ceiling so the metal slides, never stretches.
    private static void Panel(Frame frame, float bottom, float top, float v0, float v1, int light)
    {
        var a = frame.A + frame.Half;
        var b = frame.B + frame.Half;
        var c = frame.B - frame.Half;
        var d = frame.A - frame.Half;
        static void Vertex(Vector2 p, float y, float u, float v)
        {
            Rlgl.TexCoord2f(u,v);
            Rlgl.Vertex3f(p.X,y,p.Y);
        }
        void Face(Vector2 p, Vector2 q, float width)
        {
            Vertex(p,bottom,0,v0); Vertex(q,bottom,width,v0);
            Vertex(q,top,width,v1); Vertex(p,top,0,v1);
        }
        Rlgl.Color4ub((byte)light,(byte)light,(byte)light,255);
        Face(a,b,1);
        Face(c,d,1);
        byte shade = (byte)(light * .65f);
        Rlgl.Color4ub(shade,shade,shade,255);
        Face(b,c,.15f);
        Face(d,a,.15f);
        Vertex(a,top,0,0); Vertex(b,top,1,0); Vertex(c,top,1,.1f); Vertex(d,top,0,.1f);
        Vertex(d,bottom,0,0); Vertex(c,bottom,1,0); Vertex(b,bottom,1,.1f); Vertex(a,bottom,0,.1f);
    }

    public void Dispose() => Raylib.UnloadTexture(texture);
}

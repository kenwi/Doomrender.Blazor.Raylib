using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed partial class Editor
{
    private int canvasRevision = -1;
    private readonly List<(Vector2 A, Vector2 B, Vector2 C)[]> fills = [];
    private readonly Dictionary<Edge,WindowFrame> windows = [];
    private static readonly Color DoorColor = new(255,104,119,255);
    private readonly Dictionary<Edge,Vector2> doors = [];
    private readonly Dictionary<Edge,int> edges = [];

    private void CacheGeometry()
    {
        if (canvasRevision == Revision) return;
        fills.Clear();
        windows.Clear();
        doors.Clear();
        foreach (var door in Map.Doors) doors.Add(door.Edge,door.HalfDepth(Map));
        edges.Clear();
        foreach (var window in Map.Windows) windows.Add(window.Edge, WindowFrame.Resolve(Map,window));
        foreach (var sector in Map.Sectors)
        {
            fills.Add(Geometry.Triangles(Map,sector).ToArray());
            foreach (var edge in sector.Edges)
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
        }
        canvasRevision = Revision;
    }

    public void Draw(Camera3D? camera = null)
    {
        CacheGeometry();
        R.ClearBackground(Ink);
        R.BeginScissorMode(0, Header, CanvasWidth, Height - Header - Footer);
        for (int i = 0; i < Map.Sectors.Count; i++)
            DrawSector(i);
        if (grid) DrawGrid();

        foreach (var (edge, count) in edges)
        {
            var a = Screen(Map.Vertices[edge.A]);
            var b = Screen(Map.Vertices[edge.B]);
            var hit = new Hit(Kind.Edge, Edge: edge);
            bool faceEdge = Face is { Kind: FaceKind.Wall } wall && wall.Edge == edge;
            var color = count == 2 ? Aqua : Muted;
            if (doors.TryGetValue(edge, out var halfDepth))
            {
                var offset = halfDepth * zoom;
                R.DrawLineEx(a + offset, b + offset, 2, DoorColor);
                R.DrawLineEx(a - offset, b - offset, 2, DoorColor);
                R.DrawLineEx(a - offset, a + offset, 2, DoorColor);
                R.DrawLineEx(b - offset, b + offset, 2, DoorColor);
                color = DoorColor;
            }
            if (windows.TryGetValue(edge, out var frame))
            {
                var offset = frame.Offset * zoom;
                R.DrawLineEx(a + offset, b + offset, 2, Amber);
                if (offset.LengthSquared() > 1)
                {
                    R.DrawLineEx(a, a + offset, 2, Amber);
                    R.DrawLineEx(b, b + offset, 2, Amber);
                }
                color = Amber;
            }
            R.DrawLineEx(a, b, selected == hit || hover == hit || faceEdge ? 4 : zoom < 9 ? 1 : 2,
                selected == hit || faceEdge ? Amber : hover == hit ? Text : color);
        }

        for (int i = 0; i < Map.Vertices.Count; i++)
        {
            var hit = new Hit(Kind.Vertex, i);
            var v = Screen(Map.Vertices[i]);
            if (zoom >= 7 || selected == hit || hover == hit)
                Corner(v, selected == hit ? Amber : Text, selected == hit || hover == hit ? 6 : 3);
        }
        for (int i = 0; i < Map.Sprites.Count; i++)
        {
            var hit = new Hit(Kind.Sprite, i);
            var sprite = Map.Sprites[i];
            if (zoom < 10 && selected != hit && hover != hit)
                R.DrawCircleV(Screen(sprite.Position),Math.Clamp(zoom*.5f,1,4),Amber);
            else if (!string.IsNullOrEmpty(sprite.Frame))
                R.DrawCircleV(Screen(sprite.Position), selected == hit || hover == hit ? 8 : 6, Amber);
            else Marker(Screen(sprite.Position), sprite.Image, selected == hit, hover == hit);
        }
        if (camera is { } view && Map.Sectors.Count > 0)
        {
            var eye = Screen(new Vector2(view.Position.X,view.Position.Z));
            var forward = view.Target - view.Position;
            var direction = new Vector2(forward.X,forward.Z);
            if (direction.LengthSquared() > .0001f)
            {
                direction = Vector2.Normalize(direction);
                var side = new Vector2(-direction.Y,direction.X);
                foreach (var sign in new[] { -1,1 })
                    R.DrawLineEx(eye,eye + direction*24 + side*sign*15,2,Aqua);
            }
            R.DrawCircleV(eye,6,Ink);
            R.DrawCircleV(eye,4,Aqua);
        }
        DrawInteraction();
        if (message.Length > 0 && R.GetTime() < expires)
        {
            int w = Math.Min(CanvasWidth - 40, R.MeasureText(message, 18) + 32);
            int left = (CanvasWidth - w) / 2, top = Height - Footer - 60;
            R.DrawRectangle(left, top, w, 40, Ink);
            R.DrawRectangle(left, top, 4, 40, Amber);
            Label(message, left + 16, top + 11, Text, 18);
        }
        R.EndScissorMode();
        Interface(true);
    }

    private void DrawGrid()
    {
        float spacing = zoom * gridSize;
        while (spacing < 10) spacing *= 2;
        var zero = Screen(Vector2.Zero);
        Color Tone(int index) => index == 0 ? new Color(124, 156, 176, 88) :
            new Color(125, 150, 174, index % 4 == 0 ? 42 : 17);
        for (int i = (int)MathF.Ceiling(-zero.X / spacing); zero.X + i * spacing < CanvasWidth; i++)
        {
            int x = (int)(zero.X + i * spacing);
            R.DrawLine(x, Header, x, Height - Footer, Tone(i));
        }
        for (int i = (int)MathF.Ceiling((Header - zero.Y) / spacing); zero.Y + i * spacing < Height - Footer; i++)
        {
            int y = (int)(zero.Y + i * spacing);
            R.DrawLine(0, y, CanvasWidth, y, Tone(i));
        }
    }

    private void DrawSector(int id)
    {
        var sector = Map.Sectors[id];
        var hit = new Hit(Kind.Sector, id);
        bool faceFill = Face is { } face && face.Sector == id && face.Kind != FaceKind.Wall;
        var fill = selected == hit || faceFill ? new Color(86, 64, 41, 255) :
            hover == hit ? new Color(50, 69, 83, 255) :
            sector.Sky ? new Color(25, 52, 62, 255) : sector.FloorMaterial switch
            {
                5 => new Color(36,73,44,255),
                7 => new Color(117,48,26,255),
                12 => new Color(47,78,110,255),
                9 => new Color(84,66,31,255),
                _ => Raised
            };
        float largest = 0;
        Vector2 anchor = default;
        foreach (var (a, b, c) in fills[id])
        {
            // Geometry emits positive signed area. Raylib expects the opposite winding.
            R.DrawTriangle(Screen(a), Screen(c), Screen(b), fill);
            float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (area <= largest) continue;
            largest = area;
            anchor = (a + b + c) / 3;
        }
        if (largest * zoom * zoom < 3200) return;
        var p = Screen(anchor);
        string name = $"S{id:00}" + (sector.Sky ? "  SKY" : "");
        if (sector.Lift is { } lift) name += $"  LIFT {lift.Travel:+0.##;-0.##}";
        string heights = $"{sector.Floor:0.##} / {sector.Ceiling:0.##}";
        Label(name, (int)p.X - R.MeasureText(name, 16) / 2, (int)p.Y - 17,
            hit == selected || faceFill ? Amber : sector.Sky ? Aqua : Text);
        Label(heights, (int)p.X - R.MeasureText(heights, 14) / 2, (int)p.Y + 3, Muted, 14);
    }

    private static void Corner(Vector2 p, Color color, int size)
    {
        int x = (int)p.X - size, y = (int)p.Y - size;
        R.DrawRectangle(x - 1, y - 1, size * 2 + 2, size * 2 + 2, Ink);
        R.DrawRectangle(x, y, size * 2, size * 2, color);
    }

    private static void Marker(Vector2 p, int type, bool active, bool hot)
    {
        var color = type switch
        {
            0 => new Color(232, 135, 98, 255),
            1 => new Color(255, 226, 116, 255),
            _ => new Color(113, 212, 151, 255)
        };
        R.DrawCircleV(p, active || hot ? 13 : 10, active ? Amber : hot ? Text : color);
        R.DrawCircleV(p, 8, Ink);
        int x = (int)p.X, y = (int)p.Y;
        switch (type)
        {
            case 0:
                R.DrawRectangle(x - 4, y - 5, 8, 10, color);
                R.DrawRectangle(x - 4, y - 1, 8, 2, Ink);
                break;
            case 1:
                R.DrawCircleV(p, 4, color);
                break;
            default:
                R.DrawTriangle(new(x, y - 6), new(x - 5, y + 3), new(x + 5, y + 3), color);
                R.DrawRectangle(x - 1, y + 3, 2, 3, color);
                break;
        }
    }

    private void DrawInteraction()
    {
        if (tool == Tool.Draw)
        {
            for (int i = 0; i < draft.Count; i++)
            {
                var v = Screen(draft[i]);
                if (i > 0) R.DrawLineEx(Screen(draft[i - 1]), v, 2, Amber);
                Corner(v, Amber, i == 0 ? 6 : 4);
            }
        }
        if (!InCanvas || panning) return;
        if (!dragging && tool == Tool.Select && hover.Kind == Kind.Edge)
        {
            if (InsertionPoint(hover.Edge,World(mouse),SnapInsertion) is { } cut)
                Corner(Screen(cut), Amber, 4);
            return;
        }
        var target = Target();
        var point = Screen(target);
        bool split = tool == Tool.Draw && SplitCandidate(target) >= 0;
        if (dragging && selected.Kind == Kind.Vertex)
        {
            foreach (var sector in Map.Sectors)
                foreach (var edge in sector.Edges)
                    if (edge.A == selected.Id || edge.B == selected.Id)
                        R.DrawLineEx(point, Screen(Map.Vertices[edge.A == selected.Id ? edge.B : edge.A]), 2, Amber);
            Corner(point, Amber, 5);
        }
        else if (dragging || tool is Tool.Sprite or Tool.Enemy)
            Marker(point, dragging ? Map.Sprites[selected.Id].Image : image, true, false);
        else if (tool == Tool.Draw)
        {
            if (draft.Count > 0) R.DrawLineEx(Screen(draft[^1]), point, 2, split ? Aqua : Amber);
            if (!split && draft.Count > 1) R.DrawLineEx(point, Screen(draft[0]), 1, Muted);
            Corner(point, Text, 4);
        }
        else return;
        string caption = split ? "SPLIT" : draft.Count > 2 && target == draft[0] ? "CLOSE" : $"{target.X:0.##}, {target.Y:0.##}";
        int width = R.MeasureText(caption, 14) + 16;
        int x = Math.Min((int)point.X + 16, CanvasWidth - width - 6);
        int y = Math.Max(Header + 6, (int)point.Y - 34);
        R.DrawRectangle(x, y, width, 24, Ink);
        Label(caption, x + 8, y + 5, Amber, 14);
    }
}

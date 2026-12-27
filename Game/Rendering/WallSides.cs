using System.Numerics;

namespace Doomrender;

// Shared wall-side geometry for drawing, picking and selection outlines.
internal readonly record struct WallSideGeometry(int Sector, Edge Edge, Vector2 A, Vector2 B,
    Sector Room, Sector? Neighbor, Window? Window, WindowFrame Frame)
{
    public bool HasFrame => Frame.Depth != 0 && ReferenceEquals(Frame.Side, Room);

    public IEnumerable<(Vector2 A, Vector2 B, WallSpan Span)> Faces()
    {
        foreach (var span in WallSpans.For(Room, Neighbor, Window))
        {
            if (HasFrame)
            {
                var c = B + Frame.Offset;
                var d = A + Frame.Offset;
                yield return (d, c, span);
                yield return (A, d, span);
                yield return (c, B, span);
            }
            else yield return (A, B, span);
        }
    }

    public IEnumerable<(float Height, bool Sill)> Caps()
    {
        if (!HasFrame) yield break;
        foreach (var span in WallSpans.For(Room, Neighbor, Window))
        {
            bool sill = span.Top == Window!.Sill;
            yield return (sill ? span.Top : span.Bottom, sill);
        }
    }
}

internal static class WallSides
{
    public static IEnumerable<WallSideGeometry> All(Level map)
    {
        var owners = map.Sectors.SelectMany((s, i) => s.Edges.Select(e => (Edge: e, Room: s, Index: i)))
            .ToLookup(pair => pair.Edge);
        var windows = map.Windows.ToDictionary(w => w.Edge);
        var frames = map.Windows.ToDictionary(w => w.Edge, w => WindowFrame.Resolve(map, w));
        for (int i = 0; i < map.Sectors.Count; i++)
        {
            var sector = map.Sectors[i];
            var loop = sector.Loop.Select(v => map.Vertices[v]).ToArray();
            double area = 0;
            for (int k = 0; k < loop.Length; k++)
                area += (double)loop[k].X * (loop[(k + 1) % loop.Length].Y - loop[(k + loop.Length - 1) % loop.Length].Y);
            int n = 0;
            foreach (var edge in sector.Edges)
            {
                var a = loop[n++];
                var b = loop[n % loop.Length];
                if (area < 0) (a, b) = (b, a);
                var neighbor = owners[edge].Select(p => p.Room).FirstOrDefault(other => other != sector);
                yield return new(i, edge, a, b, sector, neighbor,
                    windows.GetValueOrDefault(edge), frames.GetValueOrDefault(edge));
            }
        }
    }
}

using System.Numerics;

namespace Doomrender;

internal static class Hearing
{
    public static Dictionary<Edge, (int A, int B)> Portals(Level map)
    {
        var owners = new Dictionary<Edge, (int A, int B)>();
        for (int i = 0; i < map.Sectors.Count; i++)
            foreach (var edge in map.Sectors[i].Edges)
            {
                if (!owners.TryGetValue(edge, out var pair)) owners[edge] = (i, -1);
                else if (pair.B < 0 && pair.A != i) owners[edge] = (pair.A, i);
            }
        return owners;
    }

    public static int Other(Dictionary<Edge, (int A, int B)> portals, Edge edge, int sector)
    {
        if (!portals.TryGetValue(edge, out var pair)) return -1;
        if (pair.A == sector) return pair.B;
        if (pair.B == sector) return pair.A;
        return -1;
    }

    // soundtraversed: 0 silent, 1 heard with no blocker, 2 heard through one blocker.
    // A second sound-block line stops the flood. Closed gaps stop it too.
    public static int[] Flood(Level map, Dictionary<Edge, (int A, int B)> portals, int start,
        Func<int, int, Edge, bool> open)
    {
        var heard = new int[map.Sectors.Count];
        if ((uint)start >= (uint)map.Sectors.Count) return heard;
        var stops = map.SoundStops != null ? new HashSet<Edge>(map.SoundStops) : [];
        var stack = new Stack<(int Sector, int Blocks)>();
        stack.Push((start, 0));
        while (stack.Count > 0)
        {
            var (sector, blocks) = stack.Pop();
            int mark = blocks + 1;
            if (heard[sector] != 0 && heard[sector] <= mark) continue;
            heard[sector] = mark;
            foreach (var edge in map.Sectors[sector].Edges)
            {
                int other = Other(portals, edge, sector);
                if (other < 0 || !open(sector, other, edge)) continue;
                int next = blocks;
                if (stops.Contains(edge))
                {
                    if (blocks > 0) continue;
                    next = 1;
                }
                stack.Push((other, next));
            }
        }
        return heard;
    }

    public static bool Sight(Level map, Dictionary<Edge, (int A, int B)> portals,
        int fromSector, Vector2 from, Vector2 to, Func<int, int, Edge, bool> open)
    {
        if ((uint)fromSector >= (uint)map.Sectors.Count) return false;
        var delta = to - from;
        float length = delta.Length();
        if (length < 0.05f) return true;
        var dir = delta / length;
        int sector = fromSector;
        float traveled = 0;
        for (int guard = 0; guard < 64 && traveled < length - 0.02f; guard++)
        {
            float best = float.PositiveInfinity;
            int next = -1;
            Edge crossing = default;
            foreach (var edge in map.Sectors[sector].Edges)
            {
                if (!Crosses(map.Vertices[edge.A], map.Vertices[edge.B], from, dir, traveled, length, out float at))
                    continue;
                if (at >= best) continue;
                best = at;
                next = Other(portals, edge, sector);
                crossing = edge;
            }
            if (float.IsPositiveInfinity(best))
                return Geometry.Contains(map, map.Sectors[sector], to);
            if (next < 0 || !open(sector, next, crossing)) return false;
            traveled = best;
            sector = next;
        }
        return true;
    }

    private static bool Crosses(Vector2 a, Vector2 b, Vector2 origin, Vector2 dir, float min, float max, out float at)
    {
        at = 0;
        var side = b - a;
        float den = dir.X * side.Y - dir.Y * side.X;
        if (MathF.Abs(den) < 0.00001f) return false;
        var offset = a - origin;
        float t = (offset.X * side.Y - offset.Y * side.X) / den;
        float u = (offset.X * dir.Y - offset.Y * dir.X) / den;
        if (t <= min + 0.0001f || t >= max || u is < 0 or > 1) return false;
        at = t;
        return true;
    }
}

using System.Numerics;

namespace Doomrender;

public static class Geometry
{
    private const double Epsilon = 0.00001;
    private static double Cross(Vector2 a, Vector2 b, Vector2 c) =>
        ((double)b.X-a.X)*(c.Y-a.Y) - ((double)b.Y-a.Y)*(c.X-a.X);

    private static bool OnSegment(Vector2 p, Vector2 a, Vector2 b) =>
        Math.Abs(Cross(a,b,p)) < Epsilon && Vector2.Dot(p-a,p-b) <= 0;

    // Boundary points belong to neither interior. Neighbors may share a full edge.
    public static bool Contains(Level map, Sector sector, Vector2 point)
    {
        bool inside = false;
        foreach (var edge in sector.Edges)
        {
            var a = map.Vertices[edge.A];
            var b = map.Vertices[edge.B];
            if (OnSegment(point,a,b)) return false;
            if ((a.Y > point.Y) != (b.Y > point.Y) &&
                (Cross(a,b,point) > 0) == (b.Y > a.Y)) inside = !inside;
        }
        return inside;
    }

    public static IEnumerable<(Vector2 A, Vector2 B, Vector2 C)> Triangles(Level map, Sector sector)
    {
        var points = sector.Loop.Select(i => map.Vertices[i]).ToList();
        double area = 0;
        for (int i = 1; i + 1 < points.Count; i++)
            area += Cross(points[0],points[i],points[i+1]);
        if (Math.Abs(area) < Epsilon) throw new InvalidDataException("Sector has no area");
        if (area < 0) points.Reverse();

        // Clip convex ears without removing split points from the editable boundary.
        while (points.Count >= 3)
        {
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                var a = points[(i+n-1)%n];
                var b = points[i];
                var c = points[(i+1)%n];
                var turn = Cross(a,b,c);
                if (turn < -Epsilon) continue;
                if (turn > Epsilon)
                {
                    if (points.Any(p => p != a && p != b && p != c &&
                        Cross(a,b,p) >= -Epsilon && Cross(b,c,p) >= -Epsilon &&
                        Cross(c,a,p) >= -Epsilon)) continue;
                    yield return (a,b,c);
                }
                points.RemoveAt(i);
                break;
            }
            if (points.Count == n) throw new InvalidDataException("Invalid polygon");
        }
    }

    internal static bool InteriorSegment(Level map, Sector sector, Vector2 a, Vector2 b)
    {
        if (!Contains(map,sector,(a+b)/2)) return false;
        foreach (var edge in sector.Edges)
            if (Intersects(a,b,map.Vertices[edge.A],map.Vertices[edge.B])) return false;
        return true;
    }

    private static bool Intersects(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        if (a != c && a != d && OnSegment(a,c,d) || b != c && b != d && OnSegment(b,c,d) ||
            c != a && c != b && OnSegment(c,a,b) || d != a && d != b && OnSegment(d,a,b))
            return true;
        return Cross(a,b,c)*Cross(a,b,d) < 0 && Cross(c,d,a)*Cross(c,d,b) < 0;
    }

    public static void Validate(Level map)
    {
        static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidDataException(message);
        }
        static bool Bounded(float f) => Math.Abs(f) <= 10000;
        static bool Valid(Vector2 v) => Bounded(v.X) && Bounded(v.Y);
        if (map.Version != 1 || map.Vertices == null || map.Sectors == null ||
            map.Windows == null || map.Doors == null || map.Sprites == null)
            throw new InvalidDataException("Unsupported or incomplete map");
        Require(map.Vertices.Count <= 4096 && map.Sectors.Count <= 1024 &&
            map.Sprites.Count <= 4096 && map.Windows.Count + map.Doors.Count <= 4096, "Map too large");
        Require(map.Vertices.All(Valid), "Invalid coordinates");
        var used = new Dictionary<Vector2,int>();
        var edges = new Dictionary<Edge,int>();
        var interiors = new List<(Vector2 Center, Vector2 Min, Vector2 Max)>();
        foreach (var s in map.Sectors)
        {
            if (s?.Loop == null || s.Loop.Count is < 3 or > 1024 ||
                s.Loop.Distinct().Count() != s.Loop.Count)
                throw new InvalidDataException("Use at least three distinct corners");
            Require(Bounded(s.Floor) && Bounded(s.Ceiling) && s.Floor < s.Ceiling,
                "Ceiling must be above floor");
            if (s.Lift is { } lift)
            {
                Require(lift.Travel != 0 && Bounded(s.Floor + lift.Travel), "Invalid lift travel");
                Require(s.Ceiling - HighestFloor(s) >= 1.8f, "Raise the ceiling for lift clearance");
                Require(lift.ReturnDelay is null or >= 0 and <= 3600, "Invalid lift return delay");
            }
            if (s.Door is { } door)
            {
                Require(Bounded(door.OpenCeiling) && door.OpenCeiling > s.Floor, "Invalid door height");
                Require(door.OpenCeiling - s.Floor >= 1.8f, "Door needs standing clearance");
                Require(door.Group >= 0, "Invalid door group");
            }
            Require(s.Light is >= 0 and <= 255, "Light must be between 0 and 255");
            Require((uint)s.WallMaterial < Palette.Materials.Length &&
                (uint)s.FloorMaterial < Palette.Materials.Length &&
                (uint)s.CeilingMaterial < Palette.Materials.Length, "Unknown material");
            Require(ValidTexture(s.WallTexture) && ValidTexture(s.FloorTexture) && ValidTexture(s.CeilingTexture),
                "Invalid texture name");
            Require(Bounded(s.FloorOffsetX) && Bounded(s.FloorOffsetY) &&
                Bounded(s.CeilingOffsetX) && Bounded(s.CeilingOffsetY), "Invalid texture offset");
            if (s.WallFaces != null)
            {
                var seenWalls = new HashSet<Edge>();
                foreach (var wall in s.WallFaces)
                {
                    if (wall is null) throw new InvalidDataException("Wall face must belong to the sector");
                    Require(seenWalls.Add(wall.Edge) && s.Edges.Contains(wall.Edge),
                        "Wall face must belong to the sector");
                    Require((uint)wall.Material < Palette.Materials.Length, "Unknown material");
                    Require(ValidTexture(wall.Upper) && ValidTexture(wall.Middle) && ValidTexture(wall.Lower),
                        "Invalid texture name");
                    Require(Bounded(wall.OffsetX) && Bounded(wall.OffsetY), "Invalid texture offset");
                    Require(wall.Anchor == -1 || (uint)wall.Anchor < map.Vertices.Count, "Invalid texture anchor");
                }
            }
            foreach (int index in s.Loop)
            {
                Require((uint)index < map.Vertices.Count, "Missing vertex");
                var point = map.Vertices[index];
                Require(used.TryAdd(point,index) || used[point] == index, "Share matching corners");
            }
            foreach (var edge in s.Edges)
            {
                edges[edge] = edges.GetValueOrDefault(edge)+1;
                Require(edges[edge] <= 2, "Too many sectors on edge");
            }
        }
        // Sweep along X so dragging one corner on a large map does not test every edge pair.
        var sorted = edges.Keys.Select(e => (Edge:e,
            Min:Vector2.Min(map.Vertices[e.A],map.Vertices[e.B]),
            Max:Vector2.Max(map.Vertices[e.A],map.Vertices[e.B]))).OrderBy(e => e.Min.X).ToArray();
        for (int i = 0; i < sorted.Length; i++)
        {
            var a = sorted[i];
            for (int j = i + 1; j < sorted.Length && sorted[j].Min.X <= a.Max.X; j++)
            {
                var b = sorted[j];
                if (a.Max.Y < b.Min.Y || b.Max.Y < a.Min.Y) continue;
                Require(!Intersects(map.Vertices[a.Edge.A],map.Vertices[a.Edge.B],
                    map.Vertices[b.Edge.A],map.Vertices[b.Edge.B]), "Edges cross or need splitting");
            }
        }

        foreach (var s in map.Sectors)
        {
            var triangles = Triangles(map,s).ToArray();
            if (triangles.Length == 0) throw new InvalidDataException("Sector too narrow");
            var first = triangles[0];
            var center = (first.A+first.B+first.C)/3;
            var min = center;
            var max = center;
            foreach (int v in s.Loop)
            {
                min = Vector2.Min(min,map.Vertices[v]);
                max = Vector2.Max(max,map.Vertices[v]);
            }
            // Interior samples also catch identical outlines with no crossing edges.
            for (int i = 0; i < interiors.Count; i++)
            {
                var prior = interiors[i];
                if (prior.Max.X <= min.X || prior.Max.Y <= min.Y ||
                    prior.Min.X >= max.X || prior.Min.Y >= max.Y) continue;
                var other = map.Sectors[i];
                Require(!Contains(map,s,prior.Center) && !Contains(map,other,center) &&
                    !s.Loop.Any(v => Contains(map,other,map.Vertices[v])) &&
                    !other.Loop.Any(v => Contains(map,s,map.Vertices[v])), "Sectors overlap");
            }
            interiors.Add((center,min,max));
        }
        static float HighestFloor(Sector s) => s.Floor + Math.Max(0,s.Lift?.Travel ?? 0);
        var seen = new HashSet<Edge>();
        foreach (var w in map.Windows)
        {
            if (w == null || !seen.Add(w.Edge) || edges.GetValueOrDefault(w.Edge) != 2)
                throw new InvalidDataException("A window needs one shared edge");
            Require(w.Sill < w.Lintel && map.Owners(w.Edge).All(s =>
                w.Sill >= HighestFloor(s) && w.Lintel <= s.Ceiling), "Window must fit both sectors throughout lift travel");
            Require(w.Depth is null or >= -8 and <= 8, "Window depth must be between -8 and 8");
        }
        foreach (var door in map.Doors)
        {
            if (door == null || !seen.Add(door.Edge) || edges.GetValueOrDefault(door.Edge) != 2)
                throw new InvalidDataException("A door needs a shared edge without a window or door");
            Require(door.Depth is >= .125f and <= 2, "Door depth must be between 0.125 and 2");
            var rooms = map.Owners(door.Edge).ToArray();
            Require(rooms.Min(s => s.Ceiling) - rooms.Max(s => s.Floor) >= 1.8f,
                "Door needs standing clearance");
        }
        foreach (var sprite in map.Sprites)
        {
            Require(sprite != null && Valid(sprite.Position) && Bounded(sprite.Elevation) &&
                Bounded(sprite.OffsetX) && Bounded(sprite.OffsetY) && float.IsFinite(sprite.Angle),
                "Invalid sprite");
            bool framed = !string.IsNullOrEmpty(sprite!.Frame);
            Require(framed ? sprite.Frame!.Length is >= 4 and <= 8 : (uint)sprite.Image < Palette.Images.Length,
                "Invalid sprite");
            Require(sprite.Family == null || sprite.Family.Length == 4, "Invalid sprite");
        }
        if (map.Spawn is { } spawn)
            Require(Valid(new Vector2(spawn.X, spawn.Y)) && float.IsFinite(spawn.Yaw), "Invalid spawn");
        if (map.SoundStops != null)
            foreach (var edge in map.SoundStops)
                Require((uint)edge.A < map.Vertices.Count && (uint)edge.B < map.Vertices.Count && edge.A != edge.B,
                    "Invalid sound block");
        Require(map.Music == null || map.Music.Length is >= 1 and <= 8, "Invalid music");
    }

    private static bool ValidTexture(string? name) =>
        name == null || name.Length is >= 1 and <= 8;
}

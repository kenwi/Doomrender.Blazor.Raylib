using System.Numerics;
using Raylib_cs;

namespace Doomrender;

internal static class FacePicker
{
    private static Vector3 At(Vector2 p, float h) => new(p.X, h, p.Y);

    public static FaceId? Pick(Level map, Ray ray) => Pick(map, ray, out _);

    public static FaceId? Pick(Level map, Ray ray, out float distance)
    {
        distance = float.PositiveInfinity;
        var origin = ray.Position;
        var direction = ray.Direction;
        if (direction.LengthSquared() < 1e-12f) return null;
        direction = Vector3.Normalize(direction);

        FaceId? best = null;
        float bestDistance = float.PositiveInfinity;

        void Consider(FaceId id, Vector3 a, Vector3 b, Vector3 c)
        {
            if (!Hit(origin, direction, a, b, c, out float hit) || hit >= bestDistance) return;
            bestDistance = hit;
            best = id;
        }

        void Quad(FaceId id, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Consider(id, a, b, c);
            Consider(id, a, c, d);
        }

        for (int i = 0; i < map.Sectors.Count; i++)
        {
            var sector = map.Sectors[i];
            foreach (var (a, b, c) in Geometry.Triangles(map, sector))
            {
                Consider(FaceId.Floor(i), At(a, sector.Floor), At(c, sector.Floor), At(b, sector.Floor));
                if (!sector.Sky)
                    Consider(FaceId.Ceiling(i), At(a, sector.Ceiling), At(b, sector.Ceiling), At(c, sector.Ceiling));
            }
        }
        foreach (var side in WallSides.All(map))
        {
            var id = FaceId.Wall(side.Sector, side.Edge);
            foreach (var (a, b, span) in side.Faces())
                Wall(id, a, b, span);
            foreach (var (height, sill) in side.Caps())
            {
                var c = side.B + side.Frame.Offset;
                var d = side.A + side.Frame.Offset;
                if (sill) Quad(id, At(side.A, height), At(d, height), At(c, height), At(side.B, height));
                else Quad(id, At(side.A, height), At(side.B, height), At(c, height), At(d, height));
            }
        }
        distance = bestDistance;
        return best;

        void Wall(FaceId id, Vector2 a, Vector2 b, WallSpan span) =>
            Quad(id, At(a, span.Bottom), At(b, span.Bottom), At(b, span.Top), At(a, span.Top));
    }

    public static void Draw(Level map, FaceId face)
    {
        if (!face.Matches(map)) return;
        var sector = map.Sectors[face.Sector];
        var color = new Color(255, 183, 78, 255);
        void Line(Vector3 a, Vector3 b)
        {
            if (Vector3.DistanceSquared(a, b) < 1e-8f) return;
            Raylib.DrawCylinderEx(a, b, 0.03f, 0.03f, 6, color);
        }

        if (face.Kind is FaceKind.Floor or FaceKind.Ceiling)
        {
            float height = face.Kind == FaceKind.Floor ? sector.Floor : sector.Ceiling;
            foreach (var edge in sector.Edges)
                Line(At(map.Vertices[edge.A], height), At(map.Vertices[edge.B], height));
            return;
        }

        foreach (var side in WallSides.All(map))
        {
            if (side.Sector != face.Sector || side.Edge != face.Edge) continue;
            foreach (var (a, b, span) in side.Faces())
                Outline(a, b, span);
            foreach (var (height, _) in side.Caps())
            {
                var c = side.B + side.Frame.Offset;
                var d = side.A + side.Frame.Offset;
                Line(At(side.A, height), At(side.B, height));
                Line(At(side.B, height), At(c, height));
                Line(At(c, height), At(d, height));
                Line(At(d, height), At(side.A, height));
            }
        }

        void Outline(Vector2 p, Vector2 q, WallSpan span)
        {
            Line(At(p, span.Bottom), At(q, span.Bottom));
            Line(At(q, span.Bottom), At(q, span.Top));
            Line(At(q, span.Top), At(p, span.Top));
            Line(At(p, span.Top), At(p, span.Bottom));
        }
    }

    // Two-sided Möller-Trumbore so the camera can pick faces from either side while flying.
    private static bool Hit(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float distance)
    {
        distance = 0;
        var e1 = b - a;
        var e2 = c - a;
        var p = Vector3.Cross(direction, e2);
        float det = Vector3.Dot(e1, p);
        if (MathF.Abs(det) < 1e-8f) return false;
        float inv = 1 / det;
        var t = origin - a;
        float u = Vector3.Dot(t, p) * inv;
        if (u is < 0 or > 1) return false;
        var q = Vector3.Cross(t, e1);
        float v = Vector3.Dot(direction, q) * inv;
        if (v < 0 || u + v > 1) return false;
        distance = Vector3.Dot(e2, q) * inv;
        return distance > 1e-4f;
    }
}

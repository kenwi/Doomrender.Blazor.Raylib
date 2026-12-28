using System.Numerics;
using Raylib_cs;

namespace Doomrender;

internal static class SpriteBillboard
{
    public static void Axes(Camera3D camera, out Vector3 right, out Vector3 up)
    {
        right = Vector3.Normalize(Vector3.Cross(camera.Target - camera.Position, camera.Up));
        up = Vector3.Normalize(camera.Up);
    }

    public static void Corners(Vector3 anchor, Vector3 right, Vector3 up, Vector2 size, Vector2 origin,
        out Vector3 bottomLeft, out Vector3 bottomRight, out Vector3 topLeft, out Vector3 topRight)
    {
        bottomLeft = anchor - right * origin.X - up * origin.Y;
        bottomRight = bottomLeft + right * size.X;
        topLeft = bottomLeft + up * size.Y;
        topRight = bottomRight + up * size.Y;
    }

    public static bool Hit(Ray ray, Vector3 anchor, Vector3 right, Vector3 up, Vector2 size, Vector2 origin,
        out float distance, out float u, out float v)
    {
        distance = 0;
        u = v = 0;
        if (ray.Direction.LengthSquared() < 1e-12f || size.X <= 0 || size.Y <= 0) return false;
        var direction = Vector3.Normalize(ray.Direction);
        var normal = Vector3.Cross(right, up);
        float denom = Vector3.Dot(direction, normal);
        if (MathF.Abs(denom) < 1e-8f) return false;
        distance = Vector3.Dot(anchor - ray.Position, normal) / denom;
        if (distance <= 1e-4f) return false;
        var local = ray.Position + direction * distance - anchor;
        float x = Vector3.Dot(local, right) + origin.X;
        float y = Vector3.Dot(local, up) + origin.Y;
        if (x < 0 || y < 0 || x > size.X || y > size.Y) return false;
        u = x / size.X;
        v = 1 - y / size.Y;
        return true;
    }
}

using System.Numerics;

namespace Doomrender;

// Runtime only: switching maps or respawning starts with closed doors.
internal sealed class DoorMotion(Level map, Door door)
{
    private readonly Vector2 a = map.Vertices[door.A];
    private readonly Vector2 along = map.Vertices[door.B] - map.Vertices[door.A];
    public Vector2 HalfDepth { get; } = door.HalfDepth(map);
    public float Open { get; private set; }
    private float hold;

    // Measure to the panel surface, not the centerline, even near an end.
    private Vector2 ToPanel(Vector2 position)
    {
        float t = Math.Clamp(Vector2.Dot(position - a, along) / along.LengthSquared(), 0, 1);
        var delta = a + along * t - position;
        return delta - HalfDepth * Math.Clamp(Vector2.Dot(delta,HalfDepth) / HalfDepth.LengthSquared(), -1, 1);
    }

    public static bool Use(IEnumerable<DoorMotion> doors, Vector2 position, Vector2 forward)
    {
        DoorMotion? nearest = null;
        float reach = .8f;
        foreach (var door in doors)
        {
            var delta = door.ToPanel(position);
            float distance = delta.Length();
            if (distance > reach || Vector2.Dot(delta,forward) < distance * .5f) continue;
            nearest = door;
            reach = distance;
        }
        if (nearest == null) return false;
        nearest.hold = 2.5f;
        return true;
    }

    public void HoldNear(Vector2 position)
    {
        if (Open == 1 && ToPanel(position).LengthSquared() <= .5f * .5f)
            hold = Math.Max(hold, .5f);
    }

    public void Advance(Vector2 position, float dt)
    {
        if (Open == 0 && hold <= 0) return;
        hold -= dt;
        if (Open == 1 && ToPanel(position).LengthSquared() <= .5f * .5f)
            hold = Math.Max(hold, .5f);
        Open = Math.Clamp(Open + (hold > 0 ? dt / .25f : -dt / .45f), 0, 1);
    }
}

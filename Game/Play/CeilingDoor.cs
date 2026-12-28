using System.Numerics;

namespace Doomrender;

// Runtime only: Doom doors start closed and raise the sector ceiling.
internal sealed class CeilingDoor
{
    private const float Wait = 4f;
    private readonly Level map;
    private readonly List<Sector> sectors;
    private readonly float closed;
    private readonly float open;
    private readonly float speed;
    private readonly bool stayOpen;
    private float hold;
    private bool closing;
    private bool moving;

    public CeilingDoor(Level map, List<Sector> sectors, DoorSettings settings)
    {
        this.map = map;
        this.sectors = sectors;
        closed = sectors[0].Floor + DoomMap.Scale;
        open = settings.OpenCeiling;
        stayOpen = settings.StayOpen;
        speed = (settings.Blazing ? 8f : 2f) * 35f * DoomMap.Scale;
        foreach (var sector in sectors) sector.Ceiling = closed;
    }

    public bool Contains(Vector2 point)
    {
        foreach (var sector in sectors)
            if (Geometry.Contains(map, sector, point)) return true;
        return false;
    }

    public bool TryReach(Vector2 position, Vector2 forward, float reach, out float distance)
    {
        distance = reach;
        bool hit = false;
        foreach (var sector in sectors)
        {
            foreach (var edge in sector.Edges)
            {
                var a = map.Vertices[edge.A];
                var b = map.Vertices[edge.B];
                var along = b - a;
                float t = Math.Clamp(Vector2.Dot(position - a, along) / along.LengthSquared(), 0, 1);
                var delta = a + along * t - position;
                float length = delta.Length();
                if (length > distance || Vector2.Dot(delta, forward) < length * .5f) continue;
                distance = length;
                hit = true;
            }
        }
        return hit;
    }

    public void Activate()
    {
        moving = true;
        closing = false;
        hold = Wait;
    }

    public void Advance(Vector2 player, float dt)
    {
        if (!moving) return;
        float ceiling = sectors[0].Ceiling;
        if (!closing && ceiling < open)
        {
            ceiling = Math.Min(open, ceiling + speed * dt);
            Set(ceiling);
            return;
        }
        if (stayOpen || ceiling <= closed) return;
        if (Contains(player))
        {
            hold = Math.Max(hold, .5f);
            closing = false;
            return;
        }
        if (!closing)
        {
            hold -= dt;
            if (hold > 0) return;
            closing = true;
        }
        ceiling = Math.Max(closed, ceiling - speed * dt);
        Set(ceiling);
        if (ceiling <= closed)
        {
            closing = false;
            moving = false;
        }
    }

    private void Set(float ceiling)
    {
        foreach (var sector in sectors) sector.Ceiling = ceiling;
    }
}

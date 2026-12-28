using System.Numerics;

namespace Doomrender;

internal sealed class WalkSpace
{
    private const float Radius = .3f, Height = 1.8f;
    internal const float Step = .55f;
    public float Ceiling { get; private set; }
    private readonly record struct Side(Vector2 A, Vector2 B, int Neighbor, Vector2 Offset, DoorMotion? Door);
    public Dictionary<Edge,DoorMotion> Doors { get; }
    private readonly Level map;
    private readonly Dictionary<int,LiftMotion> lifts = [];
    private readonly List<CeilingDoor> ceilingDoors = [];
    private readonly List<int> supportingRooms = [];
    private readonly Side[][] sides;
    private readonly int[] touched;
    private int room;
    private float support;

    public WalkSpace(Level map)
    {
        this.map = map;
        for (int i = 0; i < map.Sectors.Count; i++)
            if (map.Sectors[i].Lift is { } settings)
                lifts.Add(i,new LiftMotion(map.Sectors[i],settings));
        Doors = map.Doors.ToDictionary(d => d.Edge, d => new DoorMotion(map,d));
        foreach (var group in map.Sectors.Where(s => s.Door != null).GroupBy(s => s.Door!.Group))
            ceilingDoors.Add(new CeilingDoor(map, [.. group], group.First().Door!));
        touched = new int[map.Sectors.Count];
        var owners = new Dictionary<Edge, (int First, int Second)>();
        var frames = map.Windows.ToDictionary(w => w.Edge, w => WindowFrame.Resolve(map,w));
        for (int i = 0; i < map.Sectors.Count; i++)
            foreach (var edge in map.Sectors[i].Edges)
                if (!frames.ContainsKey(edge) && !owners.TryAdd(edge, (i, -1)))
                    owners[edge] = (owners[edge].First, i);

        sides = map.Sectors.Select((sector, index) => sector.Edges.Select(edge =>
        {
            int neighbor = -1;
            if (owners.TryGetValue(edge, out var pair))
                neighbor = pair.First == index ? pair.Second : pair.First;
            var frame = frames.GetValueOrDefault(edge);
            return new Side(map.Vertices[edge.A], map.Vertices[edge.B], neighbor,
                ReferenceEquals(frame.Side, sector) ? frame.Offset : default, Doors.GetValueOrDefault(edge));
        }).ToArray()).ToArray();
    }

    private static float Roof(Sector sector) => sector.Sky ? float.PositiveInfinity : sector.Ceiling;

    public void UseLift()
    {
        if (lifts.TryGetValue(room,out var lift) && map.Sectors[room].Floor == support)
            lift.Activate();
    }

    public bool UseCeilingDoor(Vector2 position, Vector2 forward)
    {
        CeilingDoor? nearest = null;
        float reach = .8f;
        foreach (var door in ceilingDoors)
        {
            if (door.Contains(position))
            {
                nearest = door;
                break;
            }
            if (!door.TryReach(position, forward, reach, out float distance)) continue;
            nearest = door;
            reach = distance;
        }
        if (nearest == null) return false;
        nearest.Activate();
        return true;
    }

    public void AdvanceDoors(Vector2 position, float dt)
    {
        foreach (var door in ceilingDoors) door.Advance(position, dt);
    }

    private void RememberSupport(int count)
    {
        if (lifts.Count == 0) return;
        supportingRooms.Clear();
        for (int i = 0; i < count; i++) supportingRooms.Add(touched[i]);
    }

    public float AdvanceLifts(float dt)
    {
        if (lifts.Count == 0) return 0;
        // Stop rising while the player straddles a lower doorway.
        foreach (var (index,lift) in lifts)
            lift.Advance(dt, supportingRooms.Contains(index) ? Ceiling - Height : float.PositiveInfinity);
        float previous = support;
        support = map.Sectors[room].Floor;
        foreach (int index in supportingRooms)
            support = Math.Max(support,map.Sectors[index].Floor);
        return support - previous;
    }

    public bool Start(out Vector2 point, out float feet, out float yaw)
    {
        point = default;
        feet = yaw = 0;
        if (map.Spawn is { } spawn && TrySpawn(new Vector2(spawn.X, spawn.Y), spawn.Yaw, out point, out feet, out yaw))
            return true;
        for (room = 0; room < map.Sectors.Count; room++)
        {
            var sector = map.Sectors[room];
            if (Roof(sector) < sector.Floor + Height) continue;
            foreach (var candidate in Starts(sector))
            {
                if (!Geometry.Contains(map, sector, candidate) ||
                    !Fits(candidate, sector.Floor, 0, out support, out float roof, out int count, out _, out _)) continue;
                RememberSupport(count);
                Ceiling = roof;
                point = candidate;
                feet = support;
                var window = map.Windows.FirstOrDefault(w => sector.Edges.Contains(w.Edge));
                if (window != null)
                {
                    var aim = (map.Vertices[window.A] + map.Vertices[window.B]) / 2 - point;
                    yaw = MathF.Atan2(aim.Y, aim.X);
                }
                return true;
            }
        }
        return false;
    }

    private bool TrySpawn(Vector2 candidate, float facing, out Vector2 point, out float feet, out float yaw)
    {
        point = default;
        feet = yaw = 0;
        for (room = 0; room < map.Sectors.Count; room++)
        {
            var sector = map.Sectors[room];
            if (!Geometry.Contains(map, sector, candidate)) continue;
            if (Roof(sector) < sector.Floor + Height) continue;
            if (!Fits(candidate, sector.Floor, 0, out support, out float roof, out int count, out _, out _))
                continue;
            RememberSupport(count);
            Ceiling = roof;
            point = candidate;
            feet = support;
            yaw = facing;
            return true;
        }
        return false;
    }

    private IEnumerable<Vector2> Starts(Sector sector)
    {
        yield return sector.Loop.Aggregate(Vector2.Zero, (p, i) => p + map.Vertices[i]) / sector.Loop.Count;
        // Triangle incenters favor clearance, even in concave rooms.
        foreach (var (a,b,c) in Geometry.Triangles(map, sector))
        {
            float x = Vector2.Distance(b,c), y = Vector2.Distance(a,c), z = Vector2.Distance(a,b);
            yield return (a*x + b*y + c*z) / (x+y+z);
            yield return (a+b+c) / 3;
        }
        foreach (var side in sides[room])
        {
            var d = Vector2.Normalize(side.B - side.A);
            var offset = new Vector2(-d.Y, d.X) * (Radius + .001f);
            yield return (side.A + side.B) / 2 + offset;
            yield return (side.A + side.B) / 2 - offset;
        }
    }

    public float Move(ref Vector2 position, ref Vector2 velocity, float feet, bool grounded, float dt)
    {
        if (velocity == default) return support;
        var next = position + velocity * dt;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (Fits(next, feet, grounded ? Step : 0, out float floor, out float roof,
                out int count, out var normal, out float depth))
            {
                position = next;
                RememberSupport(count);
                support = floor;
                Ceiling = roof;
                // Exactly on a shared edge, keep the last known interior.
                for (int i = 1; i < count; i++)
                    if (Geometry.Contains(map, map.Sectors[touched[i]], next))
                    {
                        room = touched[i];
                        break;
                    }
                return support;
            }
            next += normal * (depth + .0001f);
            velocity -= normal * Math.Min(0, Vector2.Dot(velocity, normal));
        }
        velocity = default;
        return support;
    }

    // Flood only across edges touched by the cylinder. All overlapping rooms
    // must fit the same vertical span, including both sides of a raised step.
    private bool Fits(Vector2 center, float feet, float rise, out float floor,
        out float roof, out int count, out Vector2 normal, out float depth)
    {
        normal = default;
        depth = 0;
        touched[0] = room;
        count = 1;
        floor = map.Sectors[room].Floor;
        roof = Roof(map.Sectors[room]);
        for (int i = 0; i < count; i++)
        {
            foreach (var side in sides[touched[i]])
            {
                var ab = side.B - side.A;
                float t = Math.Clamp(Vector2.Dot(center - side.A, ab) / ab.LengthSquared(), 0, 1);
                var delta = center - (side.A + ab * t);
                // Closest point on the solid window footprint, including its ends.
                if (side.Offset != default)
                    delta -= side.Offset * Math.Clamp(Vector2.Dot(delta,side.Offset) / side.Offset.LengthSquared(), 0, 1);
                bool closed = side.Door is { Open: < 1 };
                if (closed)
                {
                    var half = side.Door!.HalfDepth;
                    delta -= half * Math.Clamp(Vector2.Dot(delta,half) / half.LengthSquared(), -1, 1);
                }
                if (delta.LengthSquared() >= Radius * Radius) continue;
                if (!closed && side.Neighbor >= 0)
                {
                    if (touched.AsSpan(0, count).Contains(side.Neighbor)) continue;
                    var other = map.Sectors[side.Neighbor];
                    float bottom = Math.Max(floor, other.Floor);
                    float top = Math.Min(roof, Roof(other));
                    if (bottom <= feet + rise && Math.Max(feet, bottom) + Height <= top)
                    {
                        floor = bottom;
                        roof = top;
                        touched[count++] = side.Neighbor;
                        continue;
                    }
                }
                float distance = delta.Length();
                normal = distance > 0 ? delta / distance : Vector2.Zero;
                depth = Radius - distance;
                return false;
            }
        }
        return true;
    }
}

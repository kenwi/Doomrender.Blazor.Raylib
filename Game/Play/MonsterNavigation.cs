using System.Numerics;

namespace Doomrender;

internal sealed partial class WalkSpace
{
    private const float MonsterClimb = 24f * DoomMap.Scale;
    private const int SearchBudget = 96;
    private readonly record struct RouteNode(int X, int Y, Footing State, Vector2 First, float Cost);
    private readonly PriorityQueue<RouteNode, float> frontier = new();
    private readonly Dictionary<(int X, int Y), float> costs = [];

    public Vector2 ChasePoint(Vector2 from, Vector2 target, int area, float radius, float height)
    {
        if (from == target || radius <= 0) return target;
        area = SteeringArea(from, area);
        if (area < 0) return target;

        // A target is usually itself a blocker. Test up to contact, keeping
        // every other actor and the entire door footprint in the collision set.
        float stop = 0;
        foreach (var circle in bodies)
            if (circle.Point == target)
                stop = radius + circle.Radius + .001f;

        float spacing = Math.Clamp(radius * .75f, .375f, 1f);
        float horizon = 12 * spacing;
        bool ClearAhead(Footing state)
        {
            var aim = target - state.Point;
            float distance = aim.Length();
            if (distance <= stop + .0001f) return true;
            var delta = aim * (Math.Min(distance - stop, horizon) / distance);
            return Traverse(ref state, delta, radius, height, MonsterClimb, slide: false);
        }

        float feet = map.Sectors[area].Floor;
        if (Probe(from, feet, MonsterClimb, radius, height, area, out float floor,
                out _, out _, out _, out _))
            feet = floor;
        var start = new Footing(from, feet, area);
        if (ClearAhead(start)) return target;

        // Bounded eight-way A*. Keep only the first stride: the caller picks
        // a heading now and re-plans against live doors and bodies next time.
        frontier.Clear();
        costs.Clear();
        frontier.Enqueue(new(0, 0, start, from, 0), 0);
        costs[(0, 0)] = 0;
        float closest = Vector2.Distance(from, target);
        var waypoint = target;
        int expanded = 0;
        while (expanded < SearchBudget && frontier.TryDequeue(out var node, out _))
        {
            if (node.Cost > costs[(node.X, node.Y)]) continue;
            expanded++;
            float remaining = Vector2.Distance(node.State.Point, target);
            if (remaining < closest)
            {
                closest = remaining;
                waypoint = node.First;
            }
            // Occasionally look past a bend, even when the detour initially
            // leads away from the target. Avoid a long trace at every cell.
            if (node.Cost > 0 && (remaining <= stop + spacing * 2 || expanded % 4 == 0)
                && ClearAhead(node.State))
                return node.First;

            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0) continue;
                int nx = node.X + x, ny = node.Y + y;
                float cost = node.Cost + spacing * (x == 0 || y == 0 ? 1 : 1.414214f);
                if (costs.TryGetValue((nx, ny), out float known) && known <= cost + .0001f) continue;
                var point = from + new Vector2(nx, ny) * spacing;
                var state = node.State;
                if (!Traverse(ref state, point - state.Point, radius, height, MonsterClimb, slide: false))
                    continue;
                costs[(nx, ny)] = cost;
                var first = node.Cost == 0 ? point : node.First;
                frontier.Enqueue(new(nx, ny, state, first, cost), cost + Vector2.Distance(point, target));
            }
        }
        return waypoint;
    }
}

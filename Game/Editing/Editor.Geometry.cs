using System.Numerics;

namespace Doomrender;

public sealed partial class Editor
{
    private int SplitCandidate(Vector2 end)
    {
        if (draft.Count == 0 || draft.Contains(end)) return -1;
        int last = Map.Vertices.IndexOf(end);
        if (last < 0) return -1;
        int first = Map.Vertices.IndexOf(draft[0]);
        if (first < 0) return -1;

        return Map.Sectors.FindIndex(sector =>
        {
            if (!sector.Loop.Contains(first) || !sector.Loop.Contains(last)) return false;
            for (int i = 1; i < draft.Count; i++)
                if (!Geometry.Contains(Map,sector,draft[i]) ||
                    !Geometry.InteriorSegment(Map,sector,draft[i-1],draft[i])) return false;
            return Geometry.InteriorSegment(Map,sector,draft[^1],end);
        });
    }

    internal void DrawPoint(Vector2 point)
    {
        if (draft.Count > 0 && point == draft[0]) { ClosePolygon(); return; }
        if (draft.Contains(point)) { Notify("This corner is already in the outline."); return; }
        int index = SplitCandidate(point);
        if (index < 0) { draft.Add(point); return; }

        if (!Edit(() =>
        {
            var sector = Map.Sectors[index];
            var loop = sector.Loop;
            int start = loop.IndexOf(Map.Vertices.IndexOf(draft[0]));
            int end = loop.IndexOf(Map.Vertices.IndexOf(point));
            var path = new List<int>();
            for (int i = 1; i < draft.Count; i++)
            {
                path.Add(Map.Vertices.Count);
                Map.Vertices.Add(draft[i]);
            }
            if (start > end)
            {
                (start,end) = (end,start);
                path.Reverse();
            }

            // Keep the original winding and share the cut in opposite directions.
            // Adjacent placement preserves owner order for signed window depths.
            var paints = sector.WallFaces?.Select(w => w.Clone()).ToList();
            sector.Loop = [.. loop.Take(start+1), .. path, .. loop.Skip(end)];
            sector.WallFaces = Faces.KeepWalls(sector, paints);
            path.Reverse();
            var created = sector with
            {
                Loop = [.. loop.GetRange(start,end-start+1), .. path]
            };
            created.WallFaces = Faces.KeepWalls(created, paints);
            Map.Sectors.Insert(index+1, created);
        })) return;
        ChangeTool(Tool.Select);
        selected = new(Kind.Sector,index+1);
        Notify("Sector split  /  Ctrl+Z to undo");
    }

    private void ClosePolygon()
    {
        if (draft.Count < 3)
        {
            Notify("Place at least three corners before closing.");
            return;
        }
        if (!Edit(() =>
        {
            var sector = new Sector();
            foreach (var point in draft)
            {
                int id = Map.Vertices.IndexOf(point);
                if (id < 0)
                {
                    id = Map.Vertices.Count;
                    Map.Vertices.Add(point);
                }
                sector.Loop.Add(id);
            }
            Map.Sectors.Add(sector);
        })) return;
        ChangeTool(Tool.Select);
        selected = new(Kind.Sector, Map.Sectors.Count - 1);
    }

    internal Vector2? InsertionPoint(Edge edge, Vector2 point, bool snap)
    {
        var a = Map.Vertices[edge.A];
        var b = Map.Vertices[edge.B];
        var cut = Project(point, a, b);
        if (!snap) return cut == a || cut == b ? null : cut;

        // Intersect with the grid instead of rounding both axes and bending the wall.
        Vector2? best = null;
        void TryAxis(float start, float end, float value, bool horizontal)
        {
            float first = MathF.Floor(Math.Min(start,end) / gridSize) + 1;
            float last = MathF.Ceiling(Math.Max(start,end) / gridSize) - 1;
            if (first > last) return;
            float line = Math.Clamp(MathF.Round(value / gridSize),first,last) * gridSize;
            var candidate = a + (b-a) * ((line-start)/(end-start));
            if (horizontal) candidate.X = line;
            else candidate.Y = line;
            if (best == null || Vector2.DistanceSquared(candidate,cut) < Vector2.DistanceSquared(best.Value,cut))
                best = candidate;
        }
        TryAxis(a.X,b.X,cut.X,true);
        TryAxis(a.Y,b.Y,cut.Y,false);
        return best;
    }

    private void SplitEdge(Edge edge, Vector2 point)
    {
        if (InsertionPoint(edge,point,SnapInsertion) is not { } cut)
        {
            Notify(SnapInsertion ? "No interior grid point. Use a finer grid or hold Shift." : "Split between the two endpoints.");
            return;
        }
        int id = Map.Vertices.Count;
        if (!Edit(() =>
        {
            Map.Vertices.Add(cut);
            foreach (var sector in Map.Owners(edge).ToArray())
            {
                Faces.SplitWall(sector, edge, id);
                var loop = sector.Loop;
                int i = loop.IndexOf(edge.A);
                // Insert after the leading endpoint, including the closing segment.
                loop.Insert(loop[(i + 1) % loop.Count] == edge.B ? i + 1 : i, id);
            }
            if (Map.Opening(edge) is { } window)
            {
                Map.Windows.Remove(window);
                Map.Windows.Add(window with { B = id });
                Map.Windows.Add(window with { A = id });
            }
            if (Map.DoorAt(edge) is { } door)
            {
                Map.Doors.Remove(door);
                Map.Doors.Add(door with { B = id });
                Map.Doors.Add(door with { A = id });
            }
        })) return;
        selected = new(Kind.Vertex, id);
        hover = default;
        Notify("Segment split");
    }

    private void Move(Vector2 point)
    {
        int id = selected.Id;
        if (selected.Kind == Kind.Sprite)
        {
            if (Map.Sprites[id].Position != point) Edit(() => Map.Sprites[id].Position = point);
            return;
        }
        if (selected.Kind != Kind.Vertex || Map.Vertices[id] == point) return;
        int match = Map.Vertices.IndexOf(point);
        if (match < 0)
        {
            Edit(() => Map.Vertices[id] = point);
            return;
        }
        if (Edit(() =>
        {
            foreach (var sector in Map.Sectors)
            {
                int i = sector.Loop.IndexOf(id);
                if (i >= 0) sector.Loop[i] = match;
            }
            Map.Windows = Map.Windows.ConvertAll(w => w with
            {
                A = w.A == id ? match : w.A,
                B = w.B == id ? match : w.B
            });
            Map.Doors = Map.Doors.ConvertAll(d => d with
            {
                A = d.A == id ? match : d.A,
                B = d.B == id ? match : d.B
            });
            Faces.ReplaceVertex(Map, id, match);
            CompactVertices();
        }))
            selected = new(Kind.Vertex, Map.Vertices.IndexOf(point));
    }

    private void CompactVertices()
    {
        var used = Map.Sectors.SelectMany(s => s.Loop).Distinct().Order().ToArray();
        var ids = new int[Map.Vertices.Count];
        for (int i = 0; i < used.Length; i++) ids[used[i]] = i;
        Map.Vertices = used.Select(i => Map.Vertices[i]).ToList();
        foreach (var sector in Map.Sectors) sector.Loop = sector.Loop.ConvertAll(i => ids[i]);
        Map.Windows = Map.Windows.ConvertAll(w => w with { A = ids[w.A], B = ids[w.B] });
        Map.Doors = Map.Doors.ConvertAll(d => d with { A = ids[d.A], B = ids[d.B] });
        Faces.RemapWalls(Map, ids);
        Faces.PruneWalls(Map);
    }

    private void DeleteSelection()
    {
        if (selected.Kind == Kind.None) return;
        if (!Edit(() =>
        {
            switch (selected.Kind)
            {
                case Kind.Sprite:
                    Map.Sprites.RemoveAt(selected.Id);
                    return;
                case Kind.Edge:
                    if (Map.Windows.RemoveAll(w => w.Edge == selected.Edge) == 0 &&
                        Map.Doors.RemoveAll(d => d.Edge == selected.Edge) == 0)
                        throw new InvalidDataException("Select a corner or sector to remove geometry.");
                    return;
                case Kind.Sector:
                    Map.Sectors.RemoveAt(selected.Id);
                    break;
                case Kind.Vertex:
                    foreach (var sector in Map.Sectors) sector.Loop.Remove(selected.Id);
                    break;
            }
            Map.Windows.RemoveAll(w => Map.Owners(w.Edge).Count() != 2);
            Map.Doors.RemoveAll(d => Map.Owners(d.Edge).Count() != 2);
            CompactVertices();
            Faces.PruneWalls(Map);
        })) return;
        selected = hover = default;
        Notify("Removed  /  Ctrl+Z to undo");
    }

    private void ToggleWindow(Edge edge)
    {
        if (Map.Opening(edge) != null)
        {
            DeleteSelection();
            return;
        }
        var owners = Map.Owners(edge).ToArray();
        float low = owners.Max(s => s.Floor), high = owners.Min(s => s.Ceiling);
        if (owners.Length != 2 || high <= low)
        {
            Notify("A window requires overlapping sector heights.");
            return;
        }
        float inset = Math.Min(1, (high - low) / 4);
        Edit(() => Map.Windows.Add(new(edge.A, edge.B, low + inset, high - inset)));
    }
}

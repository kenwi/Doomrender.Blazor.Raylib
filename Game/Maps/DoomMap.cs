using System.Numerics;
using System.Text;

namespace Doomrender;

public sealed class DoomConversion
{
    public required Level Map { get; init; }
    public required string Summary { get; init; }
    public int SourceSectors { get; init; }
    public int BuiltSectors { get; init; }
    public int SkippedSectors { get; init; }
    public int ClosedSectors { get; init; }
    public int HoleFaces { get; init; }
    public int Things { get; init; }
    public int LinedefSpecials { get; init; }
    public int SectorSpecials { get; init; }
}

public static class DoomMap
{
    public const float Scale = 1f / 32f;
    public const float Eye = 41f * Scale;

    // Doom Y grows north. Negate it so east stays on the right in Y-up 3D
    // and the 2D editor matches the automap.
    private static Vector2 World(int x, int y) => new(x * Scale, -y * Scale);

    public static DoomConversion Convert(byte[] wadBytes, string mapName)
    {
        var wad = WadFile.Read(wadBytes);
        var raw = ReadMap(wad, wadBytes, mapName);
        var (verts, segs, splits, remap) = MergeAndSplit(raw.Vertices, raw.Lines, raw.Sides);
        var (halfEdges, cycles) = ExtractCycles(verts, segs);
        var faces = BuildFaces(verts, halfEdges, cycles);
        AddVoidHoles(verts, halfEdges, cycles, faces);
        var notes = new ConvertNotes { Splits = splits, Faces = faces.Count };
        var loops = new List<(int Sector, List<int> Loop)>();
        var used = new HashSet<int>();
        for (int i = 0; i < faces.Count; i++)
        {
            if (faces[i].Void) continue;
            var holes = HoleOutlines(verts, faces, faces[i].Children);
            try
            {
                var pieces = Decompose(verts, faces[i].Points, holes);
                if (holes.Count > 0) notes.HoleFaces++;
                foreach (var piece in pieces)
                {
                    if (piece.Count < 3 || piece.Count != piece.Distinct().Count()) continue;
                    loops.Add((faces[i].Sector, piece));
                }
                used.Add(faces[i].Sector);
            }
            catch (Exception)
            {
                notes.FailedFaces++;
            }
        }

        var skipped = new List<int>();
        for (int s = 0; s < raw.Sectors.Count; s++)
            if (!used.Contains(s)) skipped.Add(s);

        var doors = FindDoors(raw);
        var map = BuildLevel(verts, raw, loops, notes, segs, remap, doors);
        map.Music = DoomSong.ForMap(mapName);
        notes.Doors = doors.Count;
        PlaceThings(map, raw, wad);
        Geometry.Validate(map);
        notes.Skipped = skipped.Count;
        notes.Built = map.Sectors.Count;
        notes.Source = raw.Sectors.Count;
        notes.Things = raw.Things.Count;
        notes.LinedefSpecials = raw.Lines.Count(l => l.Special != 0);
        notes.SectorSpecials = raw.Sectors.Count(s => s.Special != 0);
        notes.Closed = raw.Sectors.Count(s => s.Ceiling <= s.Floor);
        return new DoomConversion
        {
            Map = map,
            SourceSectors = notes.Source,
            BuiltSectors = notes.Built,
            SkippedSectors = notes.Skipped,
            ClosedSectors = notes.Closed,
            HoleFaces = notes.HoleFaces,
            Things = notes.Things,
            LinedefSpecials = notes.LinedefSpecials,
            SectorSpecials = notes.SectorSpecials,
            Summary = $"{mapName}: {notes.Built} sectors from {notes.Source}" +
                (notes.Skipped > 0 ? $", skipped {notes.Skipped}" : "") +
                (notes.HoleFaces > 0 ? $", split {notes.HoleFaces} holed faces" : "") +
                (notes.Closed > 0 ? $", opened {notes.Closed} closed sectors" : "") +
                (notes.Doors > 0 ? $", {notes.Doors} doors" : "")
        };
    }

    private sealed class ConvertNotes
    {
        public int Splits, Faces, HoleFaces, FailedFaces, Skipped, Built, Source;
        public int Things, LinedefSpecials, SectorSpecials, Closed, Doors;
    }

    private sealed class RawMap
    {
        public List<(int X, int Y)> Vertices { get; } = [];
        public List<RawSide> Sides { get; } = [];
        public List<RawLine> Lines { get; } = [];
        public List<RawSector> Sectors { get; } = [];
        public List<RawThing> Things { get; } = [];
    }

    private readonly record struct RawSide(int Sector, string Upper, string Lower, string Middle, int XOff, int YOff);
    private readonly record struct RawLine(int A, int B, int Front, int Back, int Special, int Flags, int Tag);
    private readonly record struct RawSector(int Floor, int Ceiling, string FloorFlat, string CeilingFlat, int Light, int Special, int Tag);
    private readonly record struct DoorPlan(float OpenCeiling, bool StayOpen, bool Blazing);
    private readonly record struct RawThing(int X, int Y, int Angle, int Type, int Flags);
    private readonly record struct Segment(int A, int B, int Front, int Back, int Line);
    private readonly record struct HalfEdge(int A, int B, int Right, int Left, int Line);

    private sealed class Face
    {
        public required List<int> Points { get; init; }
        public int Sector { get; init; }
        public double Area { get; init; }
        public int Parent { get; set; } = -1;
        public bool Void { get; init; }
        public List<int> Children { get; } = [];
    }

    private static RawMap ReadMap(WadFile wad, byte[] data, string mapName)
    {
        int start = wad.MapIndex(mapName);
        var lumps = new Dictionary<string, WadLump>(StringComparer.Ordinal);
        for (int i = start + 1; i < wad.Lumps.Count; i++)
        {
            if (WadFile.IsMapMarker(wad.Lumps[i].Name)) break;
            lumps[wad.Lumps[i].Name] = wad.Lumps[i];
        }
        byte[] Lump(string name) =>
            lumps.TryGetValue(name, out var lump) ? data.AsSpan(lump.Position, lump.Size).ToArray()
            : throw new InvalidDataException($"{mapName} is missing {name}");

        var map = new RawMap();
        var vertices = Lump("VERTEXES");
        if (vertices.Length % 4 != 0) throw new InvalidDataException("VERTEXES size");
        for (int i = 0; i < vertices.Length; i += 4)
            map.Vertices.Add((BitConverter.ToInt16(vertices, i), BitConverter.ToInt16(vertices, i + 2)));

        var sides = Lump("SIDEDEFS");
        if (sides.Length % 30 != 0) throw new InvalidDataException("SIDEDEFS size");
        for (int i = 0; i < sides.Length; i += 30)
            map.Sides.Add(new RawSide(
                BitConverter.ToInt16(sides, i + 28),
                Name(sides.AsSpan(i + 4, 8)),
                Name(sides.AsSpan(i + 12, 8)),
                Name(sides.AsSpan(i + 20, 8)),
                BitConverter.ToInt16(sides, i),
                BitConverter.ToInt16(sides, i + 2)));

        var sectors = Lump("SECTORS");
        if (sectors.Length % 26 != 0) throw new InvalidDataException("SECTORS size");
        for (int i = 0; i < sectors.Length; i += 26)
            map.Sectors.Add(new RawSector(
                BitConverter.ToInt16(sectors, i),
                BitConverter.ToInt16(sectors, i + 2),
                Name(sectors.AsSpan(i + 4, 8)),
                Name(sectors.AsSpan(i + 12, 8)),
                Math.Clamp((int)BitConverter.ToUInt16(sectors, i + 20), 0, 255),
                BitConverter.ToUInt16(sectors, i + 22),
                BitConverter.ToInt16(sectors, i + 24)));

        var lines = Lump("LINEDEFS");
        if (lines.Length % 14 != 0) throw new InvalidDataException("LINEDEFS size");
        for (int i = 0; i < lines.Length; i += 14)
        {
            int front = BitConverter.ToInt16(lines, i + 10);
            int back = BitConverter.ToInt16(lines, i + 12);
            map.Lines.Add(new RawLine(
                BitConverter.ToUInt16(lines, i),
                BitConverter.ToUInt16(lines, i + 2),
                front, back,
                BitConverter.ToUInt16(lines, i + 6),
                BitConverter.ToUInt16(lines, i + 4),
                BitConverter.ToUInt16(lines, i + 8)));
        }
        var things = Lump("THINGS");
        if (things.Length % 10 != 0) throw new InvalidDataException("THINGS size");
        for (int i = 0; i < things.Length; i += 10)
            map.Things.Add(new RawThing(
                BitConverter.ToInt16(things, i),
                BitConverter.ToInt16(things, i + 2),
                BitConverter.ToUInt16(things, i + 4),
                BitConverter.ToUInt16(things, i + 6),
                BitConverter.ToUInt16(things, i + 8)));
        return map;
    }

    private static string Name(ReadOnlySpan<byte> raw)
    {
        int length = raw.IndexOf((byte)0);
        if (length < 0) length = raw.Length;
        return Encoding.ASCII.GetString(raw[..length]).Trim();
    }

    private static (List<(int X, int Y)> Verts, List<Segment> Segs, int Splits, int[] Remap) MergeAndSplit(
        List<(int X, int Y)> source, List<RawLine> lines, List<RawSide> sides)
    {
        var key = new Dictionary<(int X, int Y), int>();
        var remap = new int[source.Count];
        var verts = new List<(int X, int Y)>();
        for (int i = 0; i < source.Count; i++)
        {
            if (!key.TryGetValue(source[i], out int id))
            {
                id = verts.Count;
                key[source[i]] = id;
                verts.Add(source[i]);
            }
            remap[i] = id;
        }

        var segs = new List<Segment>();
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if ((uint)line.A >= remap.Length || (uint)line.B >= remap.Length) continue;
            int a = remap[line.A], b = remap[line.B];
            if (a == b) continue;
            int front = SideSector(sides, line.Front);
            int back = SideSector(sides, line.Back);
            segs.Add(new Segment(a, b, front, back, i));
        }

        int splits = 0;
        bool changed = true;
        while (changed)
        {
            changed = false;
            var next = new List<Segment>();
            foreach (var seg in segs)
            {
                var hits = new List<(int Dist, int Vertex)>();
                var a = verts[seg.A];
                var b = verts[seg.B];
                for (int v = 0; v < verts.Count; v++)
                {
                    if (v == seg.A || v == seg.B) continue;
                    if (OnSegment(verts[v], a, b))
                    {
                        int dx = verts[v].X - a.X, dy = verts[v].Y - a.Y;
                        hits.Add((dx * dx + dy * dy, v));
                    }
                }
                if (hits.Count == 0)
                {
                    next.Add(seg);
                    continue;
                }
                hits.Sort((p, q) => p.Dist.CompareTo(q.Dist));
                int prev = seg.A;
                foreach (var hit in hits)
                {
                    if (prev != hit.Vertex) next.Add(seg with { A = prev, B = hit.Vertex });
                    prev = hit.Vertex;
                }
                if (prev != seg.B) next.Add(seg with { A = prev, B = seg.B });
                splits += hits.Count;
                changed = true;
            }
            segs = next;
        }

        var unique = new Dictionary<(int, int), Segment>();
        foreach (var seg in segs)
        {
            var edge = (Math.Min(seg.A, seg.B), Math.Max(seg.A, seg.B));
            unique.TryAdd(edge, seg);
        }
        return (verts, [.. unique.Values], splits, remap);
    }

    private static int SideSector(List<RawSide> sides, int side) =>
        (uint)side < sides.Count ? sides[side].Sector : -1;

    private static bool OnSegment((int X, int Y) p, (int X, int Y) a, (int X, int Y) b)
    {
        long cross = (long)(b.X - a.X) * (p.Y - a.Y) - (long)(b.Y - a.Y) * (p.X - a.X);
        if (cross != 0) return false;
        return (p.X - a.X) * (p.X - b.X) + (p.Y - a.Y) * (p.Y - b.Y) < 0;
    }

    private static (List<HalfEdge> HalfEdges, List<List<int>> Cycles) ExtractCycles(
        List<(int X, int Y)> verts, List<Segment> segs)
    {
        var half = new List<HalfEdge>(segs.Count * 2);
        foreach (var seg in segs)
        {
            half.Add(new HalfEdge(seg.A, seg.B, seg.Front, seg.Back, seg.Line));
            half.Add(new HalfEdge(seg.B, seg.A, seg.Back, seg.Front, seg.Line));
        }
        var outgoing = new Dictionary<int, List<(double Angle, int Index)>>();
        for (int i = 0; i < half.Count; i++)
        {
            var edge = half[i];
            double angle = Math.Atan2(verts[edge.B].Y - verts[edge.A].Y, verts[edge.B].X - verts[edge.A].X);
            if (!outgoing.TryGetValue(edge.A, out var list)) outgoing[edge.A] = list = [];
            list.Add((angle, i));
        }
        var indexAt = new int[half.Count];
        foreach (var list in outgoing.Values)
        {
            list.Sort((p, q) => p.Angle.CompareTo(q.Angle));
            for (int k = 0; k < list.Count; k++) indexAt[list[k].Index] = k;
        }

        var unused = new HashSet<int>(Enumerable.Range(0, half.Count));
        var cycles = new List<List<int>>();
        while (unused.Count > 0)
        {
            int start = unused.Min();
            int i = start;
            var loop = new List<int>();
            int guard = 0;
            while (unused.Remove(i) && guard++ < 100000)
            {
                loop.Add(i);
                int twin = i ^ 1;
                var list = outgoing[half[i].B];
                i = list[(indexAt[twin] + 1) % list.Count].Index;
            }
            if (loop.Count >= 3) cycles.Add(loop);
        }
        return (half, cycles);
    }

    private static List<Face> BuildFaces(List<(int X, int Y)> verts, List<HalfEdge> half, List<List<int>> cycles)
    {
        var faces = new List<Face>();
        foreach (var cycle in cycles)
        {
            var points = cycle.Select(i => half[i].A).ToList();
            if (points.Distinct().Count() < 3) continue;
            double area = SignedArea(verts, points);
            if (area >= 0) continue;
            int sector = MajoritySector(half, cycle);
            if (sector < 0) continue;
            faces.Add(new Face { Points = points, Sector = sector, Area = area });
        }

        for (int i = 0; i < faces.Count; i++)
        {
            var sample = InteriorSample(verts, faces[i].Points);
            int best = -1;
            double bestArea = 0;
            for (int j = 0; j < faces.Count; j++)
            {
                if (i == j) continue;
                if (!Contains(verts, faces[j].Points, sample)) continue;
                double area = Math.Abs(faces[j].Area);
                if (best < 0 || area < bestArea)
                {
                    best = j;
                    bestArea = area;
                }
            }
            faces[i].Parent = best;
            if (best >= 0) faces[best].Children.Add(i);
        }
        return faces;
    }

    // One-sided pillar loops face the surrounding sector, so their room-side
    // cycle has positive area and was dropped. Keep those as holes, not floors.
    private static void AddVoidHoles(List<(int X, int Y)> verts, List<HalfEdge> half,
        List<List<int>> cycles, List<Face> faces)
    {
        foreach (var cycle in cycles)
        {
            var points = cycle.Select(i => half[i].A).ToList();
            if (points.Distinct().Count() < 3) continue;
            double area = SignedArea(verts, points);
            if (area <= 0) continue;
            int sector = MajoritySector(half, cycle);
            if (sector < 0 || cycle.Any(i => half[i].Left >= 0)) continue;
            var sample = InteriorSample(verts, points);
            int parent = -1;
            double parentArea = 0;
            bool nested = false;
            for (int i = 0; i < faces.Count; i++)
            {
                if (faces[i].Void || !Contains(verts, faces[i].Points, sample)) continue;
                if (faces[i].Sector != sector)
                {
                    nested = true;
                    break;
                }
                double faceArea = Math.Abs(faces[i].Area);
                if (parent < 0 || faceArea < parentArea)
                {
                    parent = i;
                    parentArea = faceArea;
                }
            }
            if (nested || parent < 0) continue;
            faces.Add(new Face { Points = points, Sector = sector, Area = area, Void = true, Parent = parent });
            faces[parent].Children.Add(faces.Count - 1);
        }
    }

    private static int MajoritySector(List<HalfEdge> half, List<int> cycle)
    {
        var counts = new Dictionary<int, int>();
        foreach (int i in cycle)
        {
            int sector = half[i].Right;
            if (sector < 0) continue;
            counts[sector] = counts.GetValueOrDefault(sector) + 1;
        }
        if (counts.Count == 0) return -1;
        return counts.MaxBy(p => p.Value).Key;
    }

    private static List<List<int>> HoleOutlines(List<(int X, int Y)> verts, List<Face> faces, List<int> children)
    {
        if (children.Count == 0) return [];
        var parent = children.ToDictionary(c => c, c => c);
        int Find(int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }
        var owner = new Dictionary<int, int>();
        foreach (int child in children)
        foreach (int v in faces[child].Points)
        {
            if (owner.TryGetValue(v, out int other)) parent[Find(child)] = Find(other);
            else owner[v] = child;
        }
        var groups = children.GroupBy(Find);
        var outlines = new List<List<int>>();
        foreach (var group in groups)
        {
            var members = group.ToList();
            if (members.Count == 1)
            {
                outlines.Add(faces[members[0]].Points);
                continue;
            }
            var counts = new Dictionary<(int, int), int>();
            var directed = new Dictionary<(int, int), (int A, int B)>();
            foreach (int child in members)
            {
                var pts = faces[child].Points;
                for (int i = 0; i < pts.Count; i++)
                {
                    int a = pts[i], b = pts[(i + 1) % pts.Count];
                    var key = (Math.Min(a, b), Math.Max(a, b));
                    counts[key] = counts.GetValueOrDefault(key) + 1;
                    directed[key] = (a, b);
                }
            }
            var border = counts.Where(p => p.Value == 1).Select(p => directed[p.Key]).ToList();
            var loops = WalkEdges(border, verts);
            if (loops.Count == 0) throw new InvalidDataException("Hole union failed");
            outlines.Add(loops.MaxBy(loop => Math.Abs(SignedArea(verts, loop)))!);
        }
        return outlines;
    }

    private static List<List<int>> WalkEdges(List<(int A, int B)> edges, List<(int X, int Y)> verts)
    {
        var adj = new Dictionary<int, List<int>>();
        for (int i = 0; i < edges.Count; i++)
        {
            Add(edges[i].A, i);
            Add(edges[i].B, i);
        }
        void Add(int v, int i)
        {
            if (!adj.TryGetValue(v, out var list)) adj[v] = list = [];
            list.Add(i);
        }

        var unused = new HashSet<int>(Enumerable.Range(0, edges.Count));
        var loops = new List<List<int>>();
        while (unused.Count > 0)
        {
            int start = unused.Min();
            var (a, b) = edges[start];
            unused.Remove(start);
            var loop = new List<int> { a };
            int prev = a, cur = b, guard = 0;
            while (cur != loop[0] && guard++ < 10000)
            {
                loop.Add(cur);
                double incoming = Math.Atan2(verts[cur].Y - verts[prev].Y, verts[cur].X - verts[prev].X);
                int best = -1, next = -1;
                double bestTurn = 0;
                if (adj.TryGetValue(cur, out var options))
                foreach (int i in options)
                {
                    if (!unused.Contains(i)) continue;
                    int nxt = edges[i].A == cur ? edges[i].B : edges[i].A;
                    double outgoing = Math.Atan2(verts[nxt].Y - verts[cur].Y, verts[nxt].X - verts[cur].X);
                    double turn = (outgoing - incoming) % (Math.PI * 2);
                    if (turn < 0) turn += Math.PI * 2;
                    if (best < 0 || turn < bestTurn)
                    {
                        best = i;
                        next = nxt;
                        bestTurn = turn;
                    }
                }
                if (best < 0) break;
                unused.Remove(best);
                prev = cur;
                cur = next;
            }
            if (cur == loop[0] && loop.Count >= 3) loops.Add(loop);
        }
        return loops;
    }

    private static List<List<int>> Decompose(List<(int X, int Y)> verts, List<int> outer, List<List<int>> holes)
    {
        outer = Orient(verts, outer, ccw: true);
        holes = holes.Select(h => Orient(verts, h, ccw: false)).ToList();
        if (holes.Count == 0) return [outer];
        var tris = Triangulate(verts, outer, holes);
        var merged = MergeTriangles(verts, tris);
        if (PiecesOk(verts, merged, holes)) return merged;
        var pieces = tris.Select(t => new List<int> { t.A, t.B, t.C }).ToList();
        if (PiecesOk(verts, pieces, holes)) return pieces;
        throw new InvalidDataException("Holed sector triangulation failed");
    }

    private static bool PiecesOk(List<(int X, int Y)> verts, List<List<int>> pieces, List<List<int>> holes)
    {
        var samples = pieces.Select(p => InteriorSample(verts, p)).ToList();
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i].Count < 3 || pieces[i].Count != pieces[i].Distinct().Count()) return false;
            if (SelfIntersects(verts, pieces[i])) return false;
            foreach (var hole in holes)
                if (Contains(verts, Orient(verts, pieces[i], true), InteriorSample(verts, hole))) return false;
            for (int j = i + 1; j < pieces.Count; j++)
                if (Contains(verts, Orient(verts, pieces[i], true), samples[j]) ||
                    Contains(verts, Orient(verts, pieces[j], true), samples[i])) return false;
        }
        return true;
    }

    private sealed class Node
    {
        public int I;
        public double X, Y;
        public Node Prev = null!, Next = null!;
    }

    private static Node LinkedRing(List<(int X, int Y)> verts, List<int> loop, bool clockwise)
    {
        var pts = Orient(verts, loop, ccw: !clockwise);
        Node? start = null, last = null;
        foreach (int i in pts)
        {
            var node = new Node { I = i, X = verts[i].X, Y = verts[i].Y };
            if (last != null) { last.Next = node; node.Prev = last; }
            else start = node;
            last = node;
        }
        last!.Next = start!;
        start!.Prev = last;
        return start;
    }

    private static List<(int A, int B, int C)> Triangulate(
        List<(int X, int Y)> verts, List<int> outer, List<List<int>> holes)
    {
        var ring = LinkedRing(verts, outer, clockwise: false);
        var holeRings = holes.Select(h => LinkedRing(verts, h, clockwise: true)).ToList();
        if (holeRings.Count > 0) ring = EliminateHoles(ring, holeRings);
        var triangles = new List<(int A, int B, int C)>();
        Earcut(ring, triangles);
        return triangles.Where(t => t.A != t.B && t.B != t.C && t.C != t.A &&
            Math.Abs(SignedArea(verts, [t.A, t.B, t.C])) >= 1).ToList();
    }

    private static Node EliminateHoles(Node outer, List<Node> holes)
    {
        var queue = holes.Select(h => (Left: Leftmost(h), Hole: h)).OrderByDescending(h => h.Left.X).ToList();
        var remaining = queue.Select(q => q.Hole).ToList();
        foreach (var (left, hole) in queue)
        {
            remaining.Remove(hole);
            outer = EliminateHole(left, outer, remaining);
        }
        return outer;
    }

    private static Node Leftmost(Node start)
    {
        var node = start;
        var best = start;
        do
        {
            if (node.X < best.X || node.X == best.X && node.Y < best.Y) best = node;
            node = node.Next;
        } while (node != start);
        return best;
    }

    private static Node EliminateHole(Node hole, Node outer, List<Node> holes)
    {
        var bridge = FindHoleBridge(hole, outer);
        if (bridge == null || BridgeHitsHoles(hole, bridge, holes) || IntersectsPolygon(hole, bridge))
            bridge = VisibleBridge(hole, outer, holes);
        if (bridge == null) throw new InvalidDataException($"No bridge for hole {hole.I}");
        SplitPolygon(bridge, hole);
        return outer;
    }

    private static Node? FindHoleBridge(Node hole, Node outer)
    {
        var p = outer;
        double hx = hole.X, hy = hole.Y, qx = double.NegativeInfinity;
        Node? m = null;
        do
        {
            if (hy <= p.Y && hy >= p.Next.Y && p.Next.Y != p.Y)
            {
                double x = p.X + (hy - p.Y) * (p.Next.X - p.X) / (p.Next.Y - p.Y);
                if (hx >= x && x > qx)
                {
                    qx = x;
                    m = p.X < p.Next.X ? p : p.Next;
                }
            }
            p = p.Next;
        } while (p != outer);
        if (m == null) return null;
        if (hole.X == m.X && hole.Y == m.Y) return m;
        var stop = m;
        double mx = m.X, my = m.Y, tanMin = double.PositiveInfinity;
        p = m;
        do
        {
            if (hx >= p.X && p.X >= mx && hx != p.X &&
                PointInTriangle(hy < my ? hx : qx, hy, mx, my, hy < my ? qx : hx, hy, p.X, p.Y))
            {
                double tan = Math.Abs(hy - p.Y) / (hx - p.X);
                if (LocallyInside(p, hole) &&
                    (tan < tanMin || tan == tanMin && (p.X > m.X || p.X == m.X && SectorContains(m, p))))
                {
                    m = p;
                    tanMin = tan;
                }
            }
            p = p.Next;
        } while (p != stop);
        return m;
    }

    private static bool BridgeHitsHoles(Node hole, Node bridge, List<Node> holes)
    {
        foreach (var other in holes)
        {
            var p = other;
            do
            {
                if (Intersects(hole, bridge, p, p.Next) &&
                    !Same(hole, p) && !Same(hole, p.Next) && !Same(bridge, p) && !Same(bridge, p.Next))
                    return true;
                p = p.Next;
            } while (p != other);
        }
        return false;
    }

    private static Node? VisibleBridge(Node hole, Node outer, List<Node> holes)
    {
        Node? best = null;
        double bestD = 0;
        var p = outer;
        do
        {
            if (!BridgeHitsHoles(hole, p, holes) && LocallyInside(p, hole) && !IntersectsPolygon(hole, p))
            {
                double d = (p.X - hole.X) * (p.X - hole.X) + (p.Y - hole.Y) * (p.Y - hole.Y);
                if (best == null || d < bestD) { best = p; bestD = d; }
            }
            p = p.Next;
        } while (p != outer);
        return best;
    }

    private static void SplitPolygon(Node a, Node b)
    {
        var a2 = new Node { I = a.I, X = a.X, Y = a.Y };
        var b2 = new Node { I = b.I, X = b.X, Y = b.Y };
        var an = a.Next;
        var bp = b.Prev;
        a.Next = b; b.Prev = a;
        a2.Next = an; an.Prev = a2;
        b2.Next = a2; a2.Prev = b2;
        bp.Next = b2; b2.Prev = bp;
    }

    private static void Earcut(Node ear, List<(int A, int B, int C)> triangles)
    {
        var stop = ear;
        int guard = 0;
        while (ear.Prev != ear.Next && guard++ < 100000)
        {
            var prev = ear.Prev;
            var next = ear.Next;
            if (IsEar(ear))
            {
                triangles.Add((prev.I, ear.I, next.I));
                prev.Next = next;
                next.Prev = prev;
                ear = next.Next;
                stop = next.Next;
                continue;
            }
            ear = next;
            if (ear != stop) continue;
            bool cured = false;
            var p = ear;
            do
            {
                if (p.I != p.Next.I && Intersects(p.Prev, p, p.Next, p.Next.Next))
                {
                    triangles.Add((p.Prev.I, p.I, p.Next.I));
                    p.Next.Next.Prev = p;
                    p.Next = p.Next.Next;
                    cured = true;
                    break;
                }
                p = p.Next;
            } while (p != ear);
            if (!cured) throw new InvalidDataException("Earcut stuck");
            stop = ear;
        }
    }

    private static bool IsEar(Node ear)
    {
        var a = ear.Prev;
        var b = ear;
        var c = ear.Next;
        if (Area(a, b, c) >= 0) return false;
        var p = ear.Next.Next;
        while (p != ear.Prev)
        {
            if (PointInTriangle(a.X, a.Y, b.X, b.Y, c.X, c.Y, p.X, p.Y) && Area(p.Prev, p, p.Next) >= 0)
                return false;
            p = p.Next;
        }
        return true;
    }

    private static List<List<int>> MergeTriangles(List<(int X, int Y)> verts, List<(int A, int B, int C)> tris)
    {
        var pieces = tris.Select(t => new List<int> { t.A, t.B, t.C }).ToList();
        bool changed = true;
        while (changed)
        {
            changed = false;
            var owners = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < pieces.Count; i++)
            for (int k = 0; k < pieces[i].Count; k++)
            {
                int a = pieces[i][k], b = pieces[i][(k + 1) % pieces[i].Count];
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (!owners.TryGetValue(key, out var list)) owners[key] = list = [];
                list.Add(i);
            }
            var merged = new bool[pieces.Count];
            var next = new List<List<int>>();
            foreach (var (edge, ids) in owners)
            {
                if (ids.Count != 2 || merged[ids[0]] || merged[ids[1]]) continue;
                int i = ids[0], j = ids[1];
                var left = pieces[i];
                var right = pieces[j];
                int u, v;
                if (HasDir(left, edge.Item1, edge.Item2) && HasDir(right, edge.Item2, edge.Item1))
                    (u, v) = (edge.Item1, edge.Item2);
                else if (HasDir(left, edge.Item2, edge.Item1) && HasDir(right, edge.Item1, edge.Item2))
                    (u, v) = (edge.Item2, edge.Item1);
                else continue;
                var p1 = Walk(left, v, u);
                var p2 = Walk(right, u, v);
                if (p1 == null || p2 == null) continue;
                var union = p1.Concat(p2).ToList();
                if (union.Count != union.Distinct().Count()) continue;
                if (Math.Abs(SignedArea(verts, union)) < 1 || SelfIntersects(verts, union)) continue;
                merged[i] = merged[j] = true;
                next.Add(union);
                changed = true;
            }
            for (int i = 0; i < pieces.Count; i++)
                if (!merged[i]) next.Add(pieces[i]);
            pieces = next;
        }
        return pieces;
    }

    private static bool HasDir(List<int> loop, int a, int b)
    {
        for (int i = 0; i < loop.Count; i++)
            if (loop[i] == a && loop[(i + 1) % loop.Count] == b) return true;
        return false;
    }

    private static List<int>? Walk(List<int> loop, int start, int end)
    {
        int k = loop.IndexOf(start);
        if (k < 0) return null;
        var path = new List<int>();
        for (int n = 0; n < loop.Count; n++)
        {
            path.Add(loop[k]);
            k = (k + 1) % loop.Count;
            if (loop[k] == end) return path;
        }
        return null;
    }

    private static Level BuildLevel(List<(int X, int Y)> verts, RawMap raw,
        List<(int Sector, List<int> Loop)> loops, ConvertNotes notes, List<Segment> segs, int[] remap,
        Dictionary<int, DoorPlan> doors)
    {
        var map = new Level();
        foreach (var (x, y) in verts)
            map.Vertices.Add(World(x, y));
        var byEdge = new Dictionary<(int, int), Segment>();
        foreach (var seg in segs)
            byEdge[(Math.Min(seg.A, seg.B), Math.Max(seg.A, seg.B))] = seg;
        foreach (var (sectorIndex, loop) in loops)
        {
            if ((uint)sectorIndex >= raw.Sectors.Count) continue;
            var src = raw.Sectors[sectorIndex];
            float floor = src.Floor * Scale;
            float ceiling = src.Ceiling * Scale;
            DoorSettings? door = null;
            if (doors.TryGetValue(sectorIndex, out var plan))
            {
                ceiling = floor + Scale;
                door = new DoorSettings(plan.OpenCeiling, sectorIndex, plan.StayOpen, plan.Blazing);
            }
            else if (ceiling <= floor) ceiling = floor + Scale;
            string wall = DominantWall(raw, sectorIndex);
            var sector = new Sector
            {
                Loop = [.. loop],
                Floor = floor,
                Ceiling = ceiling,
                Sky = src.CeilingFlat == "F_SKY1",
                Light = src.Light,
                WallMaterial = Material(wall),
                FloorMaterial = Material(src.FloorFlat),
                CeilingMaterial = Material(src.CeilingFlat == "F_SKY1" ? src.FloorFlat : src.CeilingFlat),
                WallTexture = TextureName(wall),
                FloorTexture = TextureName(src.FloorFlat),
                CeilingTexture = src.CeilingFlat == "F_SKY1" ? null : TextureName(src.CeilingFlat),
                Door = door
            };
            var faces = new List<WallFace>();
            for (int i = 0; i < loop.Count; i++)
            {
                int a = loop[i], b = loop[(i + 1) % loop.Count];
                if (!byEdge.TryGetValue((Math.Min(a, b), Math.Max(a, b)), out var seg)) continue;
                if ((uint)seg.Line >= raw.Lines.Count) continue;
                var line = raw.Lines[seg.Line];
                int sideIndex = seg.Front == sectorIndex ? line.Front
                    : seg.Back == sectorIndex ? line.Back : -1;
                if ((uint)sideIndex >= raw.Sides.Count) continue;
                var side = raw.Sides[sideIndex];
                int anchor = (uint)line.A < remap.Length ? remap[line.A] : -1;
                faces.Add(new WallFace
                {
                    A = a,
                    B = b,
                    Material = sector.WallMaterial,
                    OffsetX = side.XOff * Scale,
                    OffsetY = side.YOff * Scale,
                    Upper = TextureName(side.Upper),
                    Middle = TextureName(side.Middle) ?? sector.WallTexture,
                    Lower = TextureName(side.Lower),
                    Anchor = anchor
                });
            }
            if (faces.Count > 0) sector.WallFaces = faces;
            map.Sectors.Add(sector);
        }
        if (map.Sectors.Count == 0) throw new InvalidDataException("No convertible sectors");
        if (map.Sectors.Count > 1024) throw new InvalidDataException("Converted map exceeds sector limit");
        var stops = new HashSet<Edge>();
        foreach (var seg in segs)
        {
            if ((uint)seg.Line >= raw.Lines.Count || seg.A == seg.B) continue;
            if ((raw.Lines[seg.Line].Flags & 64) == 0) continue;
            stops.Add(new Edge(seg.A, seg.B));
        }
        if (stops.Count > 0) map.SoundStops = [.. stops];
        return map;
    }

    private static string? TextureName(string name) =>
        string.IsNullOrEmpty(name) || name == "-" ? null : name;

    private static void PlaceThings(Level map, RawMap raw, WadFile wad)
    {
        foreach (var thing in raw.Things)
        {
            var position = World(thing.X, thing.Y);
            if (thing.Type == 1)
            {
                map.Spawn = new SpawnPoint
                {
                    X = position.X,
                    Y = position.Y,
                    Yaw = -thing.Angle * MathF.PI / 180f
                };
                continue;
            }
            if (thing.Type is 2 or 3 or 4 or 11 or 14) continue;
            if ((thing.Flags & 16) != 0 || (thing.Flags & 2) == 0) continue;
            string? prefix = DoomThings.Sprite(thing.Type);
            if (prefix == null) continue;
            string? frame = DoomSprites.FindFrame(wad, prefix);
            if (frame == null) continue;
            var room = map.Sectors.FirstOrDefault(s => Geometry.Contains(map, s, position));
            if (room == null) continue;
            map.Sprites.Add(new Sprite
            {
                Position = position,
                Elevation = room.Floor,
                Frame = frame,
                Family = prefix,
                Angle = -thing.Angle * MathF.PI / 180f,
                Ambush = (thing.Flags & 8) != 0
            });
        }
    }

    // Manual doors use the back sector. Tagged door lines move every sector with that tag.
    private static readonly HashSet<int> ManualDoors = [1, 26, 27, 28, 31, 32, 33, 34, 117, 118];
    private static readonly HashSet<int> TaggedDoors =
    [
        1, 2, 3, 4, 16, 26, 27, 28, 31, 32, 33, 34, 46, 61, 63, 75, 76, 86, 90,
        105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118
    ];
    private static readonly HashSet<int> StayOpenDoors = [2, 31, 32, 33, 34, 46, 61, 86, 106, 109, 114, 118];
    private static readonly HashSet<int> BlazingDoors =
        [105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118];

    private static Dictionary<int, DoorPlan> FindDoors(RawMap raw)
    {
        var tagged = new Dictionary<int, List<int>>();
        for (int i = 0; i < raw.Sectors.Count; i++)
        {
            int tag = raw.Sectors[i].Tag;
            if (tag == 0) continue;
            if (!tagged.TryGetValue(tag, out var list)) tagged[tag] = list = [];
            list.Add(i);
        }

        var found = new Dictionary<int, DoorPlan>();
        foreach (var line in raw.Lines)
        {
            if (line.Tag == 0 && ManualDoors.Contains(line.Special))
            {
                int side = line.Back >= 0 ? line.Back : line.Front;
                if ((uint)side < raw.Sides.Count) Mark(raw.Sides[side].Sector, line.Special);
            }
            else if (line.Tag != 0 && TaggedDoors.Contains(line.Special) &&
                     tagged.TryGetValue(line.Tag, out var sectors))
            {
                foreach (int sector in sectors) Mark(sector, line.Special);
            }
        }
        return found;

        void Mark(int sector, int special)
        {
            if ((uint)sector >= raw.Sectors.Count || found.ContainsKey(sector)) return;
            if (!TryOpenCeiling(raw, sector, out float open)) return;
            found[sector] = new DoorPlan(open, StayOpenDoors.Contains(special), BlazingDoors.Contains(special));
        }
    }

    private static bool TryOpenCeiling(RawMap raw, int sector, out float open)
    {
        open = 0;
        int floor = raw.Sectors[sector].Floor;
        int lowest = int.MaxValue;
        foreach (var line in raw.Lines)
        {
            int front = SideSector(raw, line.Front);
            int back = SideSector(raw, line.Back);
            int other = front == sector ? back : back == sector ? front : -1;
            if (other < 0 || raw.Sectors[other].CeilingFlat == "F_SKY1") continue;
            lowest = Math.Min(lowest, raw.Sectors[other].Ceiling);
        }
        int raised = lowest == int.MaxValue ? floor + 128 : lowest - 4;
        if (raised < floor + 58 && lowest != int.MaxValue) raised = lowest;
        if (raised < floor + 58) return false;
        open = raised * Scale;
        return true;
    }

    private static int SideSector(RawMap raw, int side) =>
        (uint)side < raw.Sides.Count ? raw.Sides[side].Sector : -1;

    private static string DominantWall(RawMap raw, int sector)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in raw.Lines)
        {
            Add(line.Front);
            Add(line.Back);
            void Add(int side)
            {
                if ((uint)side >= raw.Sides.Count || raw.Sides[side].Sector != sector) return;
                var s = raw.Sides[side];
                string tex = FirstTexture(s.Middle, s.Upper, s.Lower);
                if (tex.Length == 0) return;
                counts[tex] = counts.GetValueOrDefault(tex) + 1;
            }
        }
        return counts.Count == 0 ? "WALL" : counts.MaxBy(p => p.Value).Key;
    }

    private static string FirstTexture(params string[] names)
    {
        foreach (var name in names)
            if (!string.IsNullOrEmpty(name) && name != "-") return name;
        return "";
    }

    private static int Material(string name)
    {
        if (string.IsNullOrEmpty(name) || name == "-") return 0;
        int hash = 17;
        foreach (char c in name) hash = hash * 33 + c;
        return Math.Abs(hash) % Palette.Materials.Length;
    }

    private static List<int> Orient(List<(int X, int Y)> verts, List<int> loop, bool ccw)
    {
        double area = SignedArea(verts, loop);
        if (ccw && area < 0 || !ccw && area > 0) return [.. loop.AsEnumerable().Reverse()];
        return [.. loop];
    }

    private static double SignedArea(List<(int X, int Y)> verts, List<int> loop)
    {
        double area = 0;
        for (int i = 0; i < loop.Count; i++)
        {
            var a = verts[loop[i]];
            var b = verts[loop[(i + 1) % loop.Count]];
            area += (double)a.X * b.Y - (double)b.X * a.Y;
        }
        return area / 2;
    }

    private static (double X, double Y) InteriorSample(List<(int X, int Y)> verts, List<int> points)
    {
        var ring = Orient(verts, points, ccw: true);
        for (int i = 0; i < ring.Count; i++)
        {
            var a = verts[ring[i]];
            var b = verts[ring[(i + 1) % ring.Count]];
            double mx = (a.X + b.X) / 2.0, my = (a.Y + b.Y) / 2.0;
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double nx = -dy, ny = dx;
            double length = Math.Sqrt(nx * nx + ny * ny);
            if (length == 0) continue;
            foreach (double dist in new[] { 0.25, 1.0, 4.0 })
            {
                var sample = (mx + dist * nx / length, my + dist * ny / length);
                if (Contains(verts, ring, sample)) return sample;
            }
        }
        return (ring.Average(v => verts[v].X), ring.Average(v => verts[v].Y));
    }

    private static bool Contains(List<(int X, int Y)> verts, List<int> points, (double X, double Y) p)
    {
        bool inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
        {
            var a = verts[points[i]];
            var b = verts[points[j]];
            if ((a.Y > p.Y) != (b.Y > p.Y) &&
                p.X < (b.X - a.X) * (p.Y - a.Y) / (double)(b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    private static bool SelfIntersects(List<(int X, int Y)> verts, List<int> loop)
    {
        for (int i = 0; i < loop.Count; i++)
        for (int j = i + 1; j < loop.Count; j++)
        {
            int a = loop[i], b = loop[(i + 1) % loop.Count];
            int c = loop[j], d = loop[(j + 1) % loop.Count];
            if (a == c || a == d || b == c || b == d) continue;
            if (Cross(verts[a], verts[b], verts[c]) * Cross(verts[a], verts[b], verts[d]) < 0 &&
                Cross(verts[c], verts[d], verts[a]) * Cross(verts[c], verts[d], verts[b]) < 0)
                return true;
        }
        return false;
    }

    private static long Cross((int X, int Y) a, (int X, int Y) b, (int X, int Y) c) =>
        (long)(b.X - a.X) * (c.Y - a.Y) - (long)(b.Y - a.Y) * (c.X - a.X);

    private static double Area(Node p, Node q, Node r) =>
        (q.Y - p.Y) * (r.X - q.X) - (q.X - p.X) * (r.Y - q.Y);

    private static bool Same(Node a, Node b) => a.X == b.X && a.Y == b.Y;

    private static bool PointInTriangle(double ax, double ay, double bx, double by, double cx, double cy, double px, double py) =>
        (cx - px) * (ay - py) - (ax - px) * (cy - py) >= 0 &&
        (ax - px) * (by - py) - (bx - px) * (ay - py) >= 0 &&
        (bx - px) * (cy - py) - (cx - px) * (by - py) >= 0;

    private static bool LocallyInside(Node a, Node b) =>
        Area(a.Prev, a, a.Next) < 0
            ? Area(a, b, a.Next) >= 0 && Area(a, a.Prev, b) >= 0
            : Area(a, b, a.Prev) < 0 || Area(a, a.Next, b) < 0;

    private static bool SectorContains(Node m, Node p) =>
        Area(m.Prev, m, p.Prev) < 0 && Area(p.Next, m, m.Next) < 0;

    private static bool IntersectsPolygon(Node a, Node b)
    {
        var p = a;
        do
        {
            if (p.I != a.I && p.Next.I != a.I && p.I != b.I && p.Next.I != b.I && Intersects(p, p.Next, a, b))
                return true;
            p = p.Next;
        } while (p != a);
        return false;
    }

    private static bool Intersects(Node p1, Node q1, Node p2, Node q2)
    {
        double o1 = Area(p1, q1, p2), o2 = Area(p1, q1, q2), o3 = Area(p2, q2, p1), o4 = Area(p2, q2, q1);
        if (o1 == 0 && OnSeg(p2, p1, q1)) return true;
        if (o2 == 0 && OnSeg(q2, p1, q1)) return true;
        if (o3 == 0 && OnSeg(p1, p2, q2)) return true;
        if (o4 == 0 && OnSeg(q1, p2, q2)) return true;
        return o1 > 0 != o2 > 0 && o3 > 0 != o4 > 0;
    }

    private static bool OnSeg(Node p, Node a, Node b) =>
        (p.X - a.X) * (p.X - b.X) + (p.Y - a.Y) * (p.Y - b.Y) < 0;
}

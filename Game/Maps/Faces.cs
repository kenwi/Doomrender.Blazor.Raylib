namespace Doomrender;

public enum FaceKind { Floor, Ceiling, Wall }

public readonly record struct FaceId(int Sector, FaceKind Kind, int A = 0, int B = 0)
{
    public Edge Edge => new(A, B);
    public static FaceId Floor(int sector) => new(sector, FaceKind.Floor);
    public static FaceId Ceiling(int sector) => new(sector, FaceKind.Ceiling);
    public static FaceId Wall(int sector, Edge edge) => new(sector, FaceKind.Wall, edge.A, edge.B);

    public bool Matches(Level map) =>
        (uint)Sector < map.Sectors.Count && Kind switch
        {
            FaceKind.Ceiling => !map.Sectors[Sector].Sky,
            FaceKind.Wall => map.Sectors[Sector].Edges.Contains(Edge),
            _ => true
        };
}

public static class Faces
{
    public static WallFace WallPaint(Sector sector, Edge edge) =>
        sector.WallFaces?.Find(w => w.Edge == edge) ??
        new WallFace { A = edge.A, B = edge.B, Material = sector.WallMaterial };

    public static WallFace EnsureWall(Sector sector, Edge edge)
    {
        sector.WallFaces ??= [];
        var found = sector.WallFaces.Find(w => w.Edge == edge);
        if (found != null) return found;
        var created = new WallFace { A = edge.A, B = edge.B, Material = sector.WallMaterial };
        sector.WallFaces.Add(created);
        return created;
    }

    public static void PruneWall(Sector sector, WallFace wall)
    {
        if (wall.Material != sector.WallMaterial || wall.OffsetX != 0 || wall.OffsetY != 0) return;
        sector.WallFaces?.Remove(wall);
        if (sector.WallFaces is { Count: 0 }) sector.WallFaces = null;
    }

    public static void PruneWalls(Level map)
    {
        foreach (var sector in map.Sectors)
        {
            if (sector.WallFaces == null) continue;
            sector.WallFaces.RemoveAll(w => !sector.Edges.Contains(w.Edge));
            foreach (var wall in sector.WallFaces.ToArray()) PruneWall(sector, wall);
            if (sector.WallFaces is { Count: 0 }) sector.WallFaces = null;
        }
    }

    public static List<WallFace>? KeepWalls(Sector sector, List<WallFace>? paints) =>
        paints?.Where(w => sector.Edges.Contains(w.Edge)).Select(w => w.Clone()).ToList() is { Count: > 0 } kept
            ? kept : null;

    public static void PaintWalls(Sector sector, int material)
    {
        sector.WallMaterial = material;
        if (sector.WallFaces == null) return;
        foreach (var wall in sector.WallFaces) wall.Material = material;
        foreach (var wall in sector.WallFaces.ToArray()) PruneWall(sector, wall);
    }

    public static void SplitWall(Sector sector, Edge edge, int inserted)
    {
        if (sector.WallFaces == null) return;
        int index = sector.WallFaces.FindIndex(w => w.Edge == edge);
        if (index < 0) return;
        var paint = sector.WallFaces[index];
        sector.WallFaces.RemoveAt(index);
        sector.WallFaces.Add(new WallFace
        {
            A = edge.A, B = inserted, Material = paint.Material,
            OffsetX = paint.OffsetX, OffsetY = paint.OffsetY
        });
        sector.WallFaces.Add(new WallFace
        {
            A = inserted, B = edge.B, Material = paint.Material,
            OffsetX = paint.OffsetX, OffsetY = paint.OffsetY
        });
    }

    public static void RemapWalls(Level map, int[] ids)
    {
        foreach (var sector in map.Sectors)
        {
            if (sector.WallFaces == null) continue;
            foreach (var wall in sector.WallFaces)
            {
                wall.A = ids[wall.A];
                wall.B = ids[wall.B];
            }
        }
    }

    public static void ReplaceVertex(Level map, int from, int to)
    {
        foreach (var sector in map.Sectors)
        {
            if (sector.WallFaces == null) continue;
            foreach (var wall in sector.WallFaces)
            {
                if (wall.A == from) wall.A = to;
                if (wall.B == from) wall.B = to;
            }
        }
    }
}

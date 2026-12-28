using Raylib_cs;

namespace Doomrender;

internal sealed partial class SceneRenderer
{
    private readonly uint[] surfaceIds = new uint[Palette.Materials.Length];
    private readonly List<(Sector Room, List<Vertex> Floor)> liftFloors = [];
    private readonly List<(Sector Room, List<Vertex> Ceiling)> doorCeilings = [];
    private readonly List<WallSide> liftWalls = [];
    private readonly List<Vertex> wallBuffer = [];

    // Only the platform and the walls touching it change during a trip.
    private void DrawLifts(bool lighting)
    {
        if (liftFloors.Count == 0 && doorCeilings.Count == 0 && liftWalls.Count == 0) return;
        foreach (var (room, floor) in liftFloors)
            DrawSurface(floor, room.FloorTexture, true, room.FloorMaterial, room.Floor);
        foreach (var (room, ceiling) in doorCeilings)
            DrawSurface(ceiling, room.CeilingTexture, true, room.CeilingMaterial, room.Ceiling);
        foreach (var side in liftWalls)
        {
            foreach (var span in WallSpans.For(side.Room, side.Neighbor, side.Window))
            {
                wallBuffer.Clear();
                string? texture = WallTexture(side.Paint, span, side.Room, side.Neighbor, side.Window);
                if (side.Frame.Depth != 0 && ReferenceEquals(side.Frame.Side, side.Room))
                    WindowWall(wallBuffer, side.A, side.B, side.Frame.Offset, span, side.Room, side.Paint,
                        texture, span.Top == side.Window!.Sill, SectorLighting.Tint(side.Room.Light), side.Map);
                else Wall(wallBuffer, side.A, side.B, span, side.Room, side.Paint, texture, side.Map);
                if (wallBuffer.Count > 0)
                    DrawSurface(wallBuffer, texture, false, side.Paint.Material, null);
            }
        }
        Rlgl.SetTexture(0);

        void DrawSurface(List<Vertex> vertices, string? texture, bool flat, int material, float? height)
        {
            uint id = surfaceIds[material];
            if (texture != null && wadSurfaces.TryGet(texture, flat, out var gpu, out _, out _, out _))
                id = gpu.Id;
            Rlgl.SetTexture(id);
            Rlgl.Begin((int)DrawMode.Triangles);
            foreach (var v in vertices)
            {
                var color = lighting ? v.Lit : v.Original;
                Rlgl.Color4ub(color.R,color.G,color.B,color.A);
                Rlgl.TexCoord2f(v.UV.X,v.UV.Y);
                Rlgl.Vertex3f(v.Position.X,height ?? v.Position.Y,v.Position.Z);
            }
            Rlgl.End();
        }
    }
}

using Raylib_cs;

namespace Doomrender;

internal sealed partial class SceneRenderer
{
    private readonly uint[] surfaceIds = new uint[Palette.Materials.Length];
    private readonly List<(Sector Room, List<Vertex> Floor)> liftFloors = [];
    private readonly List<WallSide> liftWalls = [];
    private readonly List<Vertex> wallBuffer = [];

    // Only the platform and the walls touching it change during a trip.
    private void DrawLifts(bool lighting)
    {
        if (liftFloors.Count == 0) return;
        foreach (var (room, floor) in liftFloors)
            DrawSurface(floor, room.FloorMaterial, room.Floor);
        foreach (var side in liftWalls)
        {
            wallBuffer.Clear();
            side.Emit(wallBuffer);
            if (wallBuffer.Count > 0) DrawSurface(wallBuffer, side.Room.WallMaterial, null);
        }
        Rlgl.SetTexture(0);

        void DrawSurface(List<Vertex> vertices, int material, float? height)
        {
            Rlgl.SetTexture(surfaceIds[material]);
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

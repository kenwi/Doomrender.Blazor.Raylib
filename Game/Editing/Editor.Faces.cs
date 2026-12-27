using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed partial class Editor
{
    public Rectangle FaceOverlay => new(Width - Panel, 0, Panel, Height);
    public bool OverFaceOverlay => Face != null && R.CheckCollisionPointRec(R.GetMousePosition(), FaceOverlay);

    public void SelectFace(FaceId? face)
    {
        if (face is { } id && !id.Matches(Map)) face = null;
        Face = face;
        liftPanel = false;
        if (face is not { } selectedFace)
        {
            selected = default;
            return;
        }
        selected = selectedFace.Kind == FaceKind.Wall
            ? new(Kind.Edge, Edge: selectedFace.Edge)
            : new(Kind.Sector, selectedFace.Sector);
    }

    public void ClearFace() => SelectFace(null);

    internal void SyncFace()
    {
        if (Face is { } face && !face.Matches(Map)) Face = null;
    }

    private Sector FaceSector => Map.Sectors[Face!.Value.Sector];

    private int FaceMaterial => Face!.Value.Kind switch
    {
        FaceKind.Floor => FaceSector.FloorMaterial,
        FaceKind.Ceiling => FaceSector.CeilingMaterial,
        _ => Faces.WallPaint(FaceSector, Face.Value.Edge).Material
    };

    private float FaceOffsetX => Face!.Value.Kind switch
    {
        FaceKind.Floor => FaceSector.FloorOffsetX,
        FaceKind.Ceiling => FaceSector.CeilingOffsetX,
        _ => Faces.WallPaint(FaceSector, Face.Value.Edge).OffsetX
    };

    private float FaceOffsetY => Face!.Value.Kind switch
    {
        FaceKind.Floor => FaceSector.FloorOffsetY,
        FaceKind.Ceiling => FaceSector.CeilingOffsetY,
        _ => Faces.WallPaint(FaceSector, Face.Value.Edge).OffsetY
    };

    private void SetFaceMaterial(int material) => Edit(() =>
    {
        var face = Face!.Value;
        var sector = Map.Sectors[face.Sector];
        switch (face.Kind)
        {
            case FaceKind.Floor:
                sector.FloorMaterial = material;
                sector.FloorTexture = null;
                break;
            case FaceKind.Ceiling:
                sector.CeilingMaterial = material;
                sector.CeilingTexture = null;
                break;
            default:
                var wall = Faces.EnsureWall(sector, face.Edge);
                wall.Material = material;
                wall.Upper = wall.Middle = wall.Lower = null;
                wall.Anchor = -1;
                Faces.PruneWall(sector, wall);
                break;
        }
    });

    private void SetFaceOffset(float x, float y) => Edit(() =>
    {
        var face = Face!.Value;
        var sector = Map.Sectors[face.Sector];
        switch (face.Kind)
        {
            case FaceKind.Floor:
                sector.FloorOffsetX = x;
                sector.FloorOffsetY = y;
                break;
            case FaceKind.Ceiling:
                sector.CeilingOffsetX = x;
                sector.CeilingOffsetY = y;
                break;
            default:
                var wall = Faces.EnsureWall(sector, face.Edge);
                wall.OffsetX = x;
                wall.OffsetY = y;
                Faces.PruneWall(sector, wall);
                break;
        }
    });

    public void UpdateFlyEdit()
    {
        previous = mouse;
        mouse = R.GetMousePosition();
        SyncFace();
        if (Control)
        {
            if (Key(KeyboardKey.Z))
            {
                if (Shift) History(redo, undo);
                else Undo();
            }
            if (Key(KeyboardKey.Y)) History(redo, undo);
            SyncFace();
            return;
        }
        if (Face != null && OverFaceOverlay && R.IsMouseButtonPressed(MouseButton.Left))
            FaceInterface(false, fly: true);
    }
}

using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed partial class Editor
{
    public int? SelectedSprite { get; private set; }
    public Rectangle FaceOverlay => new(Width - Panel, 0, Panel, Height);
    public bool OverFaceOverlay => (Face != null || SelectedSprite != null) &&
        R.CheckCollisionPointRec(R.GetMousePosition(), FaceOverlay);

    public void SelectFace(FaceId? face)
    {
        if (face is { } id && !id.Matches(Map)) face = null;
        StopPlayback(commit: true);
        Face = face;
        SelectedSprite = null;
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

    public void SelectSprite(int? index)
    {
        if (index is { } id && (uint)id >= (uint)Map.Sprites.Count) index = null;
        StopPlayback(commit: true);
        SelectedSprite = index;
        Face = null;
        liftPanel = false;
        selected = index is { } sprite ? new(Kind.Sprite, sprite) : default;
        cycleIndex = 0;
    }

    public void ClearFace()
    {
        SelectFace(null);
        SelectedSprite = null;
    }

    internal void SyncFace()
    {
        if (Face is { } face && !face.Matches(Map)) Face = null;
        if (SelectedSprite is { } sprite && (uint)sprite >= (uint)Map.Sprites.Count)
            SelectedSprite = null;
    }

    private string[] SpriteAnimations(Sprite sprite) => SpriteFrames.For(sprite.Frame);

    private string AnimationLabel(Sprite sprite)
    {
        var frames = SpriteAnimations(sprite);
        if (frames.Length == 0) return sprite.Frame ?? "";
        string key = DoomSprites.Key(sprite.Frame!);
        int index = Array.IndexOf(frames, key);
        if (index < 0) index = 0;
        return $"{index}  {frames[index]}";
    }

    private void CycleAnimation(Sprite sprite, int delta)
    {
        StopPlayback();
        var frames = SpriteAnimations(sprite);
        if (frames.Length == 0) return;
        string key = DoomSprites.Key(sprite.Frame!);
        int index = Array.IndexOf(frames, key);
        if (index < 0) index = 0;
        int next = (index + delta + frames.Length) % frames.Length;
        Edit(() => sprite.Frame = frames[next]);
    }

    private int cycleIndex, cycleStep;
    private float cycleTics;
    private float cycleSpeed = 1f;
    private bool playingCycle;
    public string? LiveFrame { get; private set; }
    public int? LiveSprite => LiveFrame != null ? SelectedSprite : null;
    public bool PlayingCycle => playingCycle;

    private DoomCycle[] SpriteCycles(Sprite sprite) => DoomCycles.For(sprite);

    private string CycleLabel(Sprite sprite)
    {
        var cycles = SpriteCycles(sprite);
        if (cycles.Length == 0) return "";
        int index = Math.Clamp(cycleIndex, 0, cycles.Length - 1);
        return $"{index}  {cycles[index].Name}";
    }

    private string FrameLabel(Sprite sprite)
    {
        if (LiveFrame != null)
        {
            var frames = SpriteAnimations(sprite);
            string key = DoomSprites.Key(LiveFrame);
            int index = Array.IndexOf(frames, key);
            return index >= 0 ? $"{index}  {frames[index]}" : key;
        }
        return AnimationLabel(sprite);
    }

    private void CycleSequence(Sprite sprite, int delta)
    {
        var cycles = SpriteCycles(sprite);
        if (cycles.Length == 0) return;
        cycleIndex = (cycleIndex + delta + cycles.Length) % cycles.Length;
        StartCycle(sprite, play: true);
    }

    private void ToggleCycle(Sprite sprite)
    {
        if (playingCycle) StopPlayback(commit: true);
        else StartCycle(sprite, play: true);
    }

    private string SpeedLabel => $"{cycleSpeed:0.##}x";

    private void AdjustSpeed(int delta) =>
        cycleSpeed = Math.Clamp(cycleSpeed + delta * 0.25f, 0.25f, 4f);

    private void StartCycle(Sprite sprite, bool play)
    {
        var cycles = SpriteCycles(sprite);
        if (cycles.Length == 0) return;
        cycleIndex = Math.Clamp(cycleIndex, 0, cycles.Length - 1);
        cycleStep = 0;
        cycleTics = 0;
        playingCycle = play;
        LiveFrame = cycles[cycleIndex].Steps[0].Frame;
    }

    private void StopPlayback(bool commit = false)
    {
        if (commit && LiveFrame != null && SelectedSprite is { } id && (uint)id < (uint)Map.Sprites.Count)
        {
            string frame = LiveFrame;
            Edit(() => Map.Sprites[id].Frame = frame);
        }
        playingCycle = false;
        cycleTics = 0;
        LiveFrame = null;
    }

    public void AdvanceSprites(float dt)
    {
        if (!playingCycle || SelectedSprite is not { } id || (uint)id >= (uint)Map.Sprites.Count) return;
        var sprite = Map.Sprites[id];
        var cycles = SpriteCycles(sprite);
        if (cycles.Length == 0) { StopPlayback(); return; }
        cycleIndex = Math.Clamp(cycleIndex, 0, cycles.Length - 1);
        var cycle = cycles[cycleIndex];
        if (cycle.Steps.Length == 0) { StopPlayback(); return; }
        cycleStep = Math.Clamp(cycleStep, 0, cycle.Steps.Length - 1);
        cycleTics += dt * 35f * cycleSpeed;
        while (playingCycle)
        {
            int duration = cycle.Steps[cycleStep].Tics;
            if (duration < 0)
            {
                LiveFrame = cycle.Steps[cycleStep].Frame;
                StopPlayback(commit: true);
                return;
            }
            if (cycleTics < duration) break;
            cycleTics -= duration;
            if (cycleStep + 1 < cycle.Steps.Length) cycleStep++;
            else if (cycle.Loop) cycleStep = 0;
            else
            {
                LiveFrame = cycle.Steps[cycleStep].Frame;
                StopPlayback(commit: true);
                return;
            }
            LiveFrame = cycle.Steps[cycleStep].Frame;
        }
        if (playingCycle) LiveFrame = cycle.Steps[cycleStep].Frame;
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

    private string? FaceTextureName => Face!.Value.Kind switch
    {
        FaceKind.Floor => FaceSector.FloorTexture,
        FaceKind.Ceiling => FaceSector.CeilingTexture,
        _ => Faces.WallPaint(FaceSector, Face.Value.Edge).Middle ?? FaceSector.WallTexture
    };

    private string[] FaceTextures =>
        Face!.Value.Kind == FaceKind.Wall ? WadCatalog.Walls : WadCatalog.Flats;

    private static string StepName(string[] options, string? current, int delta)
    {
        int index = Array.FindIndex(options, name => name.Equals(current, StringComparison.OrdinalIgnoreCase));
        if (index < 0) index = delta < 0 ? options.Length - 1 : 0;
        else index = (index + delta + options.Length) % options.Length;
        return options[index];
    }

    private void SetFaceTexture(string name) => Edit(() =>
    {
        var face = Face!.Value;
        var sector = Map.Sectors[face.Sector];
        switch (face.Kind)
        {
            case FaceKind.Floor:
                sector.FloorTexture = name;
                break;
            case FaceKind.Ceiling:
                sector.CeilingTexture = name;
                break;
            default:
                var wall = Faces.EnsureWall(sector, face.Edge);
                wall.Upper = wall.Middle = wall.Lower = name;
                break;
        }
    });

    private void SetSpriteFamily(Sprite sprite, int delta)
    {
        var names = WadCatalog.Sprites;
        if (names.Length == 0 || ActiveWad.File == null) return;
        string family = StepName(names, sprite.Family, delta);
        string? frame = DoomSprites.FindFrame(ActiveWad.File, family);
        Edit(() =>
        {
            sprite.Family = family;
            sprite.Frame = frame;
        });
    }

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
        if (!OverFaceOverlay || !R.IsMouseButtonPressed(MouseButton.Left)) return;
        if (Face != null) FaceInterface(false, fly: true);
        else if (SelectedSprite != null) SpriteInterface(false, fly: true);
    }
}

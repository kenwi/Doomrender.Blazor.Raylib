using Rayforge;
using Raylib_cs;
using System.Numerics;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed class Preview : IDisposable
{
    public static Action<bool>? ModeChanged { get; set; }
    public static Action<bool>? FaceEditChanged { get; set; }
    public bool Active { get; private set; }
    private readonly Flight flight = new();
    private readonly Player player = new();
    private bool playing;
    private bool hud;
    private SceneRenderer? scene;
    private int revision = -1;
    private int wadGeneration = -1;
    private bool positioned;
    private RenderTexture2D target;
    public Camera3D Camera => playing ? player.Camera : flight.Camera;

    private Editor? rendered;
    private Level? renderedMap;

    internal void Sync(Editor editor)
    {
        if (rendered != editor)
        {
            rendered = editor;
            revision = -1;
            positioned = false;
        }
        var map = playing ? player.PlayMap! : editor.PreviewMap;
        if (revision != editor.Revision || renderedMap != map || wadGeneration != ActiveWad.Generation)
        {
            scene ??= new SceneRenderer();
            scene!.Rebuild(map);
            if (playing) scene.FollowFloors(map);
            renderedMap = map;
            revision = editor.Revision;
            wadGeneration = ActiveWad.Generation;
        }
        if (playing) scene?.Adopt(map);
        if (map.Sectors.Count == 0) positioned = false;
        else if (!positioned)
        {
            flight.Reset(map);
            positioned = true;
        }
        editor.SyncFace();
    }

    public void Enter(Editor editor, GameContext context, bool play)
    {
        if (play && !player.Spawn(editor.Map))
        {
            editor.Notify("No room for a player. Increase floor space or headroom.");
            return;
        }
        playing = play;
        hud = false;
        editor.ClearFace();
        FaceEditChanged?.Invoke(false);
        Sync(editor);
        Active = true;
        ModeChanged?.Invoke(true);
        if (!context.IsBrowser) context.MouseCapture.Request();
    }

    public void UpdateSplit(Editor editor, float dt)
    {
        Sync(editor);
        if (editor.OverPreview && R.IsMouseButtonPressed(MouseButton.Left))
        {
            var bounds = editor.PreviewBounds;
            var local = R.GetMousePosition() - new Vector2(bounds.X, bounds.Y);
            var ray = R.GetScreenToWorldRayEx(local, flight.Camera, (int)bounds.Width, (int)bounds.Height);
            PickView(editor, ray, flight.Camera);
        }
        if (!editor.OverPreview) return;
        if (R.IsKeyPressed(KeyboardKey.Home)) flight.Reset(editor.Map);
        flight.Update(dt, R.IsMouseButtonDown(MouseButton.Right) ? R.GetMouseDelta() : default);
    }

    public void Update(float deltaTime, Editor editor, IMouseCapture capture)
    {
        if (R.IsKeyPressed(playing ? KeyboardKey.R : KeyboardKey.P) ||
            R.IsKeyPressed(KeyboardKey.Escape) && (playing || editor.Face == null && editor.SelectedSprite == null))
        {
            Active = false;
            playing = false;
            player.Quiet();
            editor.ClearFace();
            capture.Release();
            FaceEditChanged?.Invoke(false);
            ModeChanged?.Invoke(false);
            return;
        }
        if (!playing && R.IsKeyPressed(KeyboardKey.Escape) && (editor.Face != null || editor.SelectedSprite != null))
        {
            editor.ClearFace();
            FaceEditChanged?.Invoke(false);
            return;
        }
        if (R.IsKeyPressed(KeyboardKey.Home))
        {
            if (playing)
            {
                player.Spawn(editor.Map);
                Sync(editor);
            }
            else flight.Reset(editor.Map);
        }
        var delta = capture.ConsumeDelta();
        if (!capture.IsCaptured) delta = default;
        if (playing)
        {
            if (R.IsKeyPressed(KeyboardKey.H)) hud = !hud;
            player.Update(deltaTime,delta);
        }
        else
        {
            editor.AdvanceSprites(deltaTime);
            flight.Update(deltaTime,delta);
            bool captured = capture.IsCaptured;
            editor.UpdateFlyEdit();
            if (editor.ResumeLookRequested)
            {
                capture.Request();
                FaceEditChanged?.Invoke(false);
            }
            else if (R.IsMouseButtonPressed(MouseButton.Left) &&
                     (captured || !editor.OverFaceOverlay) &&
                     (captured || !capture.IsCaptured))
            {
                // Skip the click that only captures the mouse for looking.
                var screen = captured
                    ? new Vector2(R.GetScreenWidth() / 2f, R.GetScreenHeight() / 2f)
                    : R.GetMousePosition();
                PickView(editor, R.GetScreenToWorldRay(screen, flight.Camera), flight.Camera);
                if (editor.Face != null || editor.SelectedSprite != null)
                {
                    capture.Release();
                    FaceEditChanged?.Invoke(true);
                }
                else FaceEditChanged?.Invoke(false);
            }
        }
        Sync(editor);
    }

    private void PickView(Editor editor, Ray ray, Camera3D camera)
    {
        var face = FacePicker.Pick(editor.Map, ray, out float faceDistance);
        int sprite = scene!.PickSprite(editor.Map, camera, ray, out float spriteDistance,
            editor.LiveSprite, editor.LiveFrame);
        if (sprite >= 0 && (face == null || spriteDistance < faceDistance))
            editor.SelectSprite(sprite);
        else
            editor.SelectFace(face);
    }

    public void DrawSplit(Rectangle bounds, bool lighting, Editor editor)
    {
        int w = (int)bounds.Width, h = (int)bounds.Height;
        if (w <= 0 || h <= 0) return;
        if (target.Texture.Width != w || target.Texture.Height != h)
        {
            if (target.Id != 0) R.UnloadRenderTexture(target);
            target = R.LoadRenderTexture(w,h);
        }
        R.BeginTextureMode(target);
        scene!.Draw(flight.Camera,lighting, selected: editor.Face, map: editor.Map, sprite: editor.SelectedSprite,
            liveSprite: editor.LiveSprite, liveFrame: editor.LiveFrame, ghost: editor.PlaceGhost);
        R.EndTextureMode();
        R.DrawTextureRec(target.Texture,new Rectangle(0,0,w,-h),new Vector2(bounds.X,bounds.Y),Color.White);
    }

    public void Draw(bool captured, bool lighting, Editor editor)
    {
        scene!.Draw(Camera,lighting,playing ? player.Doors : null, playing ? null : editor.Face,
            playing ? player.PlayMap : editor.Map,
            playing ? null : editor.SelectedSprite, playing ? null : editor.LiveSprite, playing ? null : editor.LiveFrame);
        if (playing)
        {
            scene.DrawWeapon(player.WeaponFrame, player.FlashFrame, player.WeaponY);
            int aimX = R.GetScreenWidth() / 2, aimY = R.GetScreenHeight() / 2;
            R.DrawLine(aimX - 10, aimY, aimX - 3, aimY, Color.RayWhite);
            R.DrawLine(aimX + 3, aimY, aimX + 10, aimY, Color.RayWhite);
            R.DrawLine(aimX, aimY - 10, aimX, aimY - 3, Color.RayWhite);
            R.DrawLine(aimX, aimY + 3, aimX, aimY + 10, Color.RayWhite);
            if (!hud) return;
            R.DrawText($"Health  {player.Health}", 24, 24, 24, player.Dead ? Color.Red : Color.RayWhite);
            R.DrawText($"Awake  {player.Awake}    Alive  {player.Alive}", 24, 54, 20, Color.RayWhite);
            string ammo = player.Ammo < 0 ? "none" : player.Ammo.ToString();
            R.DrawText($"Ammo  {ammo}", 24, 80, 20, Color.RayWhite);
            string song = player.Track.Length > 0 ? player.Track : "no song";
            R.DrawText((player.Music ? "Music on" : "Music off") + "    " + song + "    " + player.MusicLevel + "%", 24, 106, 20, Color.LightGray);
            R.DrawText("Click or F fire    1-7 weapons    M music    , and . songs    PgUp PgDn volume    H text    Home restart", 24, 134, 18, Color.LightGray);
            return;
        }
        int cx = R.GetScreenWidth() / 2, cy = R.GetScreenHeight() / 2;
        R.DrawLine(cx - 8, cy, cx + 8, cy, Color.RayWhite);
        R.DrawLine(cx, cy - 8, cx, cy + 8, Color.RayWhite);
        if (editor.Face != null)
            editor.FaceInterface(true, fly: true);
        else if (editor.SelectedSprite != null)
            editor.SpriteInterface(true, fly: true);
        string look = captured ? "Mouse" : "Click to look";
        const string controls = "P  Editor    WASD  Fly    Q/E  Height    Click  Face or sprite";
        string hints = $"{controls}    {look} / Arrows  Look    Home  Reset    L  Light {(lighting ? "ON" : "OFF")}";
        R.DrawRectangle(16, R.GetScreenHeight()-48, R.MeasureText(hints,16)+28, 34, new Color(13,19,25,220));
        R.DrawText(hints,30,R.GetScreenHeight()-39,16,Color.RayWhite);
    }

    public void Dispose()
    {
        if (target.Id != 0) R.UnloadRenderTexture(target);
        scene?.Dispose();
    }
}

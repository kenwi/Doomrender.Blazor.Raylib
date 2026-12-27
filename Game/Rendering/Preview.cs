using Rayforge;
using Raylib_cs;
using System.Numerics;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed class Preview : IDisposable
{
    public static Action<bool>? ModeChanged { get; set; }
    public bool Active { get; private set; }
    private readonly Flight flight = new();
    private readonly Player player = new();
    private bool playing;
    private SceneRenderer? scene;
    private int revision = -1;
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
        if (revision != editor.Revision || renderedMap != map)
        {
            scene ??= new SceneRenderer();
            scene.Rebuild(map);
            renderedMap = map;
            revision = editor.Revision;
        }
        if (map.Sectors.Count == 0) positioned = false;
        else if (!positioned)
        {
            flight.Reset(map);
            positioned = true;
        }
    }

    public void Enter(Editor editor, GameContext context, bool play)
    {
        if (play && !player.Spawn(editor.Map))
        {
            editor.Notify("No room for a player. Increase floor space or headroom.");
            return;
        }
        playing = play;
        Sync(editor);
        Active = true;
        ModeChanged?.Invoke(true);
        if (!context.IsBrowser) context.MouseCapture.Request();
    }

    public void UpdateSplit(Editor editor, float dt)
    {
        Sync(editor);
        if (!editor.OverPreview) return;
        if (R.IsKeyPressed(KeyboardKey.Home)) flight.Reset(editor.Map);
        flight.Update(dt, R.IsMouseButtonDown(MouseButton.Right) ? R.GetMouseDelta() : default);
    }

    public void Update(float deltaTime, Level map, IMouseCapture capture)
    {
        if (R.IsKeyPressed(playing ? KeyboardKey.R : KeyboardKey.P) || R.IsKeyPressed(KeyboardKey.Escape))
        {
            Active = false;
            playing = false;
            capture.Release();
            ModeChanged?.Invoke(false);
            return;
        }
        if (R.IsKeyPressed(KeyboardKey.Home))
        {
            if (playing)
            {
                player.Spawn(map);
                Sync(rendered!);
            }
            else flight.Reset(map);
        }
        var delta = capture.ConsumeDelta();
        if (!capture.IsCaptured) delta = default;
        if (playing) player.Update(deltaTime,delta);
        else flight.Update(deltaTime,delta);
    }

    public void DrawSplit(Rectangle bounds, bool lighting)
    {
        int w = (int)bounds.Width, h = (int)bounds.Height;
        if (w <= 0 || h <= 0) return;
        if (target.Texture.Width != w || target.Texture.Height != h)
        {
            if (target.Id != 0) R.UnloadRenderTexture(target);
            target = R.LoadRenderTexture(w,h);
        }
        R.BeginTextureMode(target);
        scene!.Draw(flight.Camera,lighting);
        R.EndTextureMode();
        R.DrawTextureRec(target.Texture,new Rectangle(0,0,w,-h),new Vector2(bounds.X,bounds.Y),Color.White);
    }

    public void Draw(bool captured, bool lighting)
    {
        scene!.Draw(Camera,lighting,playing ? player.Doors : null);
        if (playing) return;
        string look = captured ? "Mouse" : "Click to look";
        const string controls = "P  Editor    WASD  Fly    Q/E  Height";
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

using Rayforge;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed class Preview : IDisposable
{
    public static Action<bool>? ModeChanged { get; set; }
    public bool Active { get; private set; }
    private readonly Flight flight = new();
    private SceneRenderer? scene;
    private string? builtMap;

    public void Enter(Level map, GameContext context)
    {
        var json = map.Json();
        if (builtMap != json)
        {
            scene ??= new SceneRenderer();
            scene.Rebuild(map);
            flight.Reset(map);
            builtMap = json;
        }
        Active = true;
        ModeChanged?.Invoke(true);
        if (!context.IsBrowser) context.MouseCapture.Request();
    }

    public void Update(float deltaTime, Level map, IMouseCapture capture)
    {
        if (R.IsKeyPressed(KeyboardKey.P) || R.IsKeyPressed(KeyboardKey.Escape))
        {
            Active = false;
            capture.Release();
            ModeChanged?.Invoke(false);
            return;
        }
        if (R.IsKeyPressed(KeyboardKey.Home)) flight.Reset(map);
        var delta = capture.ConsumeDelta();
        flight.Update(deltaTime, capture.IsCaptured ? delta : default);
    }

    public void Draw(bool captured)
    {
        scene!.Draw(flight.Camera);
        string look = captured ? "Mouse" : "Click to look";
        string hints = $"P  Editor    WASD  Fly    Q/E  Height    {look} / Arrows  Look    Home  Reset";
        R.DrawRectangle(16, R.GetScreenHeight()-48, R.MeasureText(hints,16)+28, 34, new Color(13,19,25,220));
        R.DrawText(hints,30,R.GetScreenHeight()-39,16,Color.RayWhite);
    }

    public void Dispose() => scene?.Dispose();
}

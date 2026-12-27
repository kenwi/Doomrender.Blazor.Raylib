using Rayforge;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed class StudioGame : GameBase
{
    private Editor editor = null!;
    private readonly Preview preview = new();

    protected override void OnInitialize()
    {
        editor = new Editor(Level.Parse(R.LoadFileText("assets/Maps/Courtyard.json")));
        MapFiles.Failed = editor.Notify;
        MapFiles.Received = text =>
        {
            var next = Level.Parse(text);
            editor.Replace(next);
            editor.Notify("Map loaded");
        };
    }

    public override void Update(float deltaTime)
    {
        if (R.IsKeyPressed(KeyboardKey.F11)) Context.Runtime.ToggleFullscreen();
        if (preview.Active)
        {
            preview.Update(deltaTime,editor.Map,Context.MouseCapture);
            return;
        }

        editor.Update();
        if (editor.SaveRequested)
        {
            editor.Notify(Context.IsBrowser ? "Download requested" : "Map saved");
            MapFiles.Save(editor.Map.Json());
        }
        if (editor.LoadRequested) MapFiles.Load();
        if (!R.IsKeyPressed(KeyboardKey.P) && !editor.PreviewRequested) return;
        if (editor.Map.Sectors.Count == 0)
        {
            editor.Notify("Draw a sector before entering 3D");
            return;
        }
        preview.Enter(editor.Map,Context);
    }

    public override void Draw()
    {
        R.BeginDrawing();
        if (preview.Active) preview.Draw(Context.MouseCapture.IsCaptured);
        else editor.Draw();
        R.EndDrawing();
    }

    public override void Dispose()
    {
        MapFiles.Received = MapFiles.Failed = null;
        preview.Dispose();
    }
}

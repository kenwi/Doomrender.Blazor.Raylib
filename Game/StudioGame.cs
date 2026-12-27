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
            preview.ResetView();
            editor.Notify("Map loaded");
        };
    }

    public override void Update(float deltaTime)
    {
        if (R.IsKeyPressed(KeyboardKey.F11)) Context.Runtime.ToggleFullscreen();
        if (R.IsKeyPressed(KeyboardKey.L)) editor.ToggleLighting();
        if (preview.Active)
        {
            preview.Update(deltaTime,editor.Map,Context.MouseCapture);
            return;
        }

        editor.Update(deltaTime);
        if (editor.Split) preview.UpdateSplit(editor,deltaTime);
        else if (editor.Map.Sectors.Count == 0) preview.ResetView();
        if (editor.SaveRequested)
        {
            editor.Notify(Context.IsBrowser ? "Download requested" : "Map saved");
            MapFiles.Save(editor.Map.Json());
        }
        if (editor.LoadRequested) MapFiles.Load();
        if (editor.Busy || R.IsKeyDown(KeyboardKey.LeftControl) || R.IsKeyDown(KeyboardKey.RightControl)) return;
        bool play = R.IsKeyPressed(KeyboardKey.R) || editor.PlayRequested;
        if (!play && !R.IsKeyPressed(KeyboardKey.P) && !editor.PreviewRequested) return;
        if (editor.Map.Sectors.Count == 0)
        {
            editor.Notify("Draw a sector before entering 3D");
            return;
        }
        preview.Enter(editor,Context,play);
    }

    public override void Draw()
    {
        R.BeginDrawing();
        if (preview.Active) preview.Draw(Context.MouseCapture.IsCaptured,editor.Lighting);
        else
        {
            editor.Draw(editor.Split ? preview.Camera : null);
            if (editor.Split) preview.DrawSplit(editor.PreviewBounds,editor.Lighting);
        }
        R.EndDrawing();
    }

    public override void Dispose()
    {
        MapFiles.Received = MapFiles.Failed = null;
        preview.Dispose();
    }
}

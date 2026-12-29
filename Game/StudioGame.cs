using Rayforge;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed class StudioGame : GameBase
{
    private readonly MapShelf shelf = new();
    private Editor editor => shelf.Current;
    private readonly Preview preview = new();

    protected override void OnInitialize()
    {
        shelf.Start();
        MapFiles.Failed = message => editor.Notify(message);
        MapFiles.Received = shelf.Import;
        WadFiles.Failed = message => editor.Notify(message);
        WadFiles.Received = shelf.AcceptWad;
    }

    public override void Update(float deltaTime)
    {
        if (R.IsKeyPressed(KeyboardKey.F11)) Context.Runtime.ToggleFullscreen();
        if (shelf.Visible)
        {
            shelf.Update();
            if (editor.Split) preview.Sync(editor);
            return;
        }
        if (R.IsKeyPressed(KeyboardKey.L)) editor.ToggleLighting();
        if (preview.Active)
        {
            preview.Update(deltaTime,editor,Context.MouseCapture);
            return;
        }

        var previous = editor;
        editor.Update(deltaTime);
        shelf.Commands();
        if (editor.Split) preview.UpdateSplit(editor,deltaTime);
        if (previous != editor || shelf.Visible) return;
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
        if (preview.Active) preview.Draw(Context.MouseCapture.IsCaptured,editor.Lighting,editor);
        else
        {
            editor.Draw(editor.Split ? preview.Camera : null);
            if (editor.Split) preview.DrawSplit(editor.PreviewBounds,editor.Lighting,editor);
            if (shelf.Visible) shelf.Draw();
        }
        R.EndDrawing();
    }

    public override void Dispose()
    {
        MapFiles.Received = MapFiles.Failed = null;
        WadFiles.Received = null;
        WadFiles.Failed = null;
        preview.Dispose();
    }
}

using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed partial class Editor(Level level)
{
    public Level Map { get; private set; } = level;
    public bool PreviewRequested { get; private set; }
    public bool PlayRequested { get; private set; }
    public bool Lighting { get; private set; } = true;
    public bool Split { get; private set; }
    public bool Quiet { get; private set; }
    public int Revision { get; private set; }
    public Level PreviewMap => dragMap ?? Map;
    public Sprite? PlaceGhost
    {
        get
        {
            if (!Placing || !InCanvas) return null;
            var position = Target();
            float floor = Map.Sectors.FirstOrDefault(s => Geometry.Contains(Map, s, position))?.Floor ?? 0;
            var sprite = new Sprite { Position = position, Image = image, Elevation = floor };
            var families = PlaceFamilies;
            if (families.Length > 0 && ActiveWad.File != null)
            {
                string family = families[Math.Clamp(PlacePick, 0, families.Length - 1)];
                sprite.Family = family;
                sprite.Frame = DoomSprites.FindFrame(ActiveWad.File, family);
            }
            else if (tool == Tool.Enemy) return null;
            return sprite;
        }
    }
    public Rectangle PreviewBounds => new(CanvasWidth + Panel, Header, Width - CanvasWidth - Panel, Height - Header - Footer);
    public bool OverPreview => Split && R.CheckCollisionPointRec(mouse, PreviewBounds) &&
        !dragging && !panning && !Control;
    public bool Busy => dragging || panning;
    private static bool Control => R.IsKeyDown(KeyboardKey.LeftControl) || R.IsKeyDown(KeyboardKey.RightControl);
    private Level? dragMap;
    private Vector2? lastTarget;
    public bool ExportRequested { get; private set; }
    public bool ImportRequested { get; private set; }
    public bool NewRequested { get; private set; }
    public bool LibraryRequested { get; private set; }
    public bool SaveAsRequested { get; private set; }
    public bool SaveRequested { get; private set; }
    public string DocumentName { get; set; } = "Untitled";
    public string? LibraryName { get; set; }
    public int SavedRevision { get; set; }
    public bool Modified => Revision != SavedRevision || draft.Count != 0;

    private enum Tool { Select, Draw, Sprite, Enemy }
    private enum Kind { None, Sector, Edge, Vertex, Sprite }
    private readonly record struct Hit(Kind Kind, int Id = -1, Edge Edge = default);

    private Tool tool;
    private Hit selected, hover;
    public FaceId? Face { get; private set; }
    private readonly List<Vector2> draft = [];
    private readonly List<Level> undo = [], redo = [];
    private int image;
    private int spritePick;
    private int enemyPick;
    private bool Placing => tool is Tool.Sprite or Tool.Enemy;
    private string[] PlaceFamilies => tool == Tool.Enemy
        ? [.. WadCatalog.Sprites.Where(family => DoomActors.TryGet(family, out _))]
        : WadCatalog.Sprites;
    private int PlacePick
    {
        get => tool == Tool.Enemy ? enemyPick : spritePick;
        set
        {
            if (tool == Tool.Enemy) enemyPick = value;
            else spritePick = value;
        }
    }
    private bool grid = true, fit = true, panning, dragging;
    private bool snapInsertions = true;
    private bool SnapInsertion => snapInsertions && grid && !Shift;
    private const float MinGrid = .125f, MaxGrid = 8;
    private float gridSize = .5f;

    internal void ResizeGrid(bool finer)
    {
        gridSize = Math.Clamp(gridSize * (finer ? .5f : 2), MinGrid, MaxGrid);
        grid = true;
    }

    internal Vector2 Snap(Vector2 point) => Vector2.Round(point / gridSize) * gridSize;

    private Vector2 center, mouse, press, previous;
    private float zoom = 24;
    private string message = "";
    private double expires;

    private int Header => Quiet ? 0 : 60;
    private int Footer => Quiet ? 0 : 38;
    private const int Panel = 280;
    private int Width => R.GetScreenWidth();
    private int Height => R.GetScreenHeight();
    private int CanvasWidth => (Width - Panel) / (Split ? 2 : 1);
    private Vector2 Origin => new(CanvasWidth / 2f, (Height + Header - Footer) / 2f);
    private Vector2 Screen(Vector2 point) => Origin + (point - center) * zoom;
    private Vector2 World(Vector2 point) => center + (point - Origin) / zoom;
    private bool InCanvas => mouse.X >= 0 && mouse.X < CanvasWidth &&
                             mouse.Y >= Header && mouse.Y < Height - Footer;
    private static bool Shift => R.IsKeyDown(KeyboardKey.LeftShift) || R.IsKeyDown(KeyboardKey.RightShift);
    private static bool Key(KeyboardKey key) => R.IsKeyPressed(key);

    private bool Shortcuts()
    {
        if (!Control) return false;
        if (Key(KeyboardKey.Z))
        {
            if (Shift) History(redo, undo);
            else Undo();
        }
        if (Key(KeyboardKey.Y)) History(redo, undo);
        if (Key(KeyboardKey.S))
        {
            if (Shift) ExportRequested = true;
            else SaveRequested = true;
        }
        if (Key(KeyboardKey.O))
        {
            if (Shift) ImportRequested = true;
            else LibraryRequested = true;
        }
        return true;
    }

    public void Notify(string message)
    {
        this.message = message;
        expires = R.IsWindowReady() ? R.GetTime() + 5 : 0;
    }

    private void ChangeTool(Tool next)
    {
        tool = next;
        liftPanel = false;
        EndDrag();
        selected = hover = default;
        Face = null;
        StopPlayback();
        SelectedSprite = null;
        draft.Clear();
    }

    private void Frame()
    {
        fit = false;
        Vector2 min = new(-1), max = new(1);
        if (Map.Vertices.Count > 0)
        {
            min = max = Map.Vertices[0];
            foreach (var p in Map.Vertices)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
        }
        center = (min + max) / 2;
        zoom = Math.Clamp(MathF.Min((CanvasWidth - 96) / Math.Max(8, max.X - min.X),
            (Height - Header - Footer - 96) / Math.Max(8, max.Y - min.Y)), .01f, 120);
    }

    // History contains complete, validated edits, never intermediate drag positions.
    private bool Edit(Action change)
    {
        var before = Map.Copy();
        try
        {
            change();
            Geometry.Validate(Map);
        }
        catch (InvalidDataException ex)
        {
            Map = before;
            Notify(ex.Message);
            return false;
        }
        if (undo.Count == 80) undo.RemoveAt(0);
        undo.Add(before);
        Revision++;
        redo.Clear();
        message = "";
        return true;
    }

    internal void Undo()
    {
        if (draft.Count > 0) draft.RemoveAt(draft.Count - 1);
        else History(undo, redo);
    }

    private void History(List<Level> from, List<Level> to)
    {
        if (from.Count == 0) return;
        to.Add(Map);
        Map = from[^1];
        Revision++;
        from.RemoveAt(from.Count - 1);
        ChangeTool(Tool.Select);
        message = "";
    }

    private static Vector2 Project(Vector2 p, Vector2 a, Vector2 b)
    {
        var d = b - a;
        return a + d * Math.Clamp(Vector2.Dot(p - a, d) / d.LengthSquared(), 0, 1);
    }

    private int NearestVertex(int except = -1)
    {
        int index = -1;
        float best = 9 * 9;
        for (int i = 0; i < Map.Vertices.Count; i++)
        {
            float d = Vector2.DistanceSquared(mouse, Screen(Map.Vertices[i]));
            if (i == except || d >= best) continue;
            best = d;
            index = i;
        }
        return index;
    }

    private Vector2 Target()
    {
        if (tool == Tool.Draw && draft.Count > 0 && Vector2.Distance(mouse, Screen(draft[0])) < 10)
            return draft[0];
        if (tool == Tool.Draw || (dragging && selected.Kind == Kind.Vertex))
        {
            int index = NearestVertex(dragging ? selected.Id : -1);
            if (index >= 0) return Map.Vertices[index];
        }
        var p = World(mouse);
        return grid && !Shift ? Snap(p) : p;
    }

    private Hit Pick()
    {
        int v = NearestVertex();
        if (v >= 0) return new(Kind.Vertex, v);
        for (int i = Map.Sprites.Count - 1; i >= 0; i--)
            if (Vector2.Distance(mouse, Screen(Map.Sprites[i].Position)) <= 11)
                return new(Kind.Sprite, i);

        var point = World(mouse);
        Hit hit = default;
        float best = 7;
        for (int i = 0; i < Map.Sectors.Count; i++)
        {
            var sector = Map.Sectors[i];
            foreach (var edge in sector.Edges)
            {
                var p = Project(point, Map.Vertices[edge.A], Map.Vertices[edge.B]);
                float d = Vector2.Distance(point, p) * zoom;
                if (d >= best) continue;
                best = d;
                hit = new(Kind.Edge, Edge: edge);
            }
            if (hit.Kind == Kind.None && Geometry.Contains(Map, sector, point))
                hit = new(Kind.Sector, i);
        }
        return hit;
    }

    public void ToggleLighting() => Lighting = !Lighting;

    public void ToggleQuiet() => Quiet = !Quiet;

    private void ToggleSplit()
    {
        Split = !Split;
        Frame();
    }

    private void EndDrag()
    {
        dragging = false;
        lastTarget = null;
        if (dragMap != null) Revision++;
        dragMap = null;
    }

    private void PreviewDrag(Vector2 point)
    {
        if (lastTarget == point) return;
        lastTarget = point;
        var candidate = Map.Copy();
        if (selected.Kind == Kind.Sprite) candidate.Sprites[selected.Id].Position = point;
        else candidate.Vertices[selected.Id] = point;
        try { Geometry.Validate(candidate); }
        catch (InvalidDataException) { return; }
        dragMap = candidate;
        Revision++;
    }

    public void Update(float dt)
    {
        NewRequested = LibraryRequested = SaveAsRequested = SaveRequested = false;
        PreviewRequested = PlayRequested = ExportRequested = ImportRequested = false;
        previous = mouse;
        mouse = R.GetMousePosition();
        SyncFace();
        AdvanceSprites(dt);
        if (fit) Frame();
        if (!Busy && !Shift && Key(KeyboardKey.Tab)) ToggleSplit();
        if (!Busy && Key(KeyboardKey.H)) ToggleQuiet();
        if (OverPreview)
        {
            hover = default;
            Shortcuts();
            return;
        }
        bool left = R.IsMouseButtonPressed(MouseButton.Left);
        if (Key(KeyboardKey.Escape))
        {
            if (dragging) EndDrag();
            else if (draft.Count > 0) draft.Clear();
            else ChangeTool(Tool.Select);
            return;
        }
        if (dragging)
        {
            if (!R.IsMouseButtonDown(MouseButton.Left))
            {
                if (InCanvas && Vector2.Distance(mouse, press) > 3) Move(Target());
                EndDrag();
            }
            else if (Split && InCanvas && Vector2.Distance(mouse, press) > 3) PreviewDrag(Target());
            return;
        }
        bool pan = R.IsMouseButtonDown(MouseButton.Middle) ||
                   R.IsMouseButtonDown(MouseButton.Right) ||
                   (R.IsKeyDown(KeyboardKey.Space) && R.IsMouseButtonDown(MouseButton.Left));
        if (pan && (panning || InCanvas))
        {
            if (panning) center -= (mouse - previous) / zoom;
            panning = true;
            return;
        }
        panning = false;
        static int Down(KeyboardKey k) => R.IsKeyDown(k) ? 1 : 0;
        center += new Vector2(Down(KeyboardKey.Right)-Down(KeyboardKey.Left),
            Down(KeyboardKey.Down)-Down(KeyboardKey.Up)) * (dt * (Shift ? 1200 : 450) / zoom);
        if (InCanvas)
        {
            float wheel = R.GetMouseWheelMove();
            if (wheel != 0)
            {
                var anchor = World(mouse);
                zoom = Math.Clamp(zoom * MathF.Pow(1.15f, wheel), .01f, 256);
                center += anchor - World(mouse);
            }
        }
        hover = InCanvas && tool == Tool.Select ? Pick() : default;
        if (left && !InCanvas)
        {
            Interface(false);
            return;
        }
        if (Shortcuts()) return;
        if (Key(KeyboardKey.F)) Frame();
        if (Key(KeyboardKey.G)) grid = !grid;
        if (Key(KeyboardKey.LeftBracket)) ResizeGrid(finer: true);
        if (Key(KeyboardKey.RightBracket)) ResizeGrid(finer: false);
        if (Key(KeyboardKey.V)) ChangeTool(Tool.Select);
        if (Key(KeyboardKey.D)) ChangeTool(Tool.Draw);
        if (Key(KeyboardKey.B)) ChangeTool(Tool.Sprite);
        if (Key(KeyboardKey.N)) ChangeTool(Tool.Enemy);
        if (Key(KeyboardKey.Backspace) && draft.Count > 0) draft.RemoveAt(draft.Count - 1);
        if (Key(KeyboardKey.Enter) && tool == Tool.Draw) { ClosePolygon(); return; }
        if (Key(KeyboardKey.Delete)) { DeleteSelection(); return; }
        if (Key(KeyboardKey.I) && hover.Kind == Kind.Edge)
        {
            SplitEdge(hover.Edge, World(mouse));
            return;
        }
        if (!left || !InCanvas) return;
        switch (tool)
        {
            case Tool.Draw:
                DrawPoint(Target());
                break;
            case Tool.Sprite:
            case Tool.Enemy:
                var position = Target();
                float floor = Map.Sectors.FirstOrDefault(s => Geometry.Contains(Map,s,position))?.Floor ?? 0;
                var placed = new Sprite { Position = position, Image = image, Elevation = floor };
                var families = PlaceFamilies;
                if (families.Length > 0 && ActiveWad.File != null)
                {
                    string family = families[Math.Clamp(PlacePick, 0, families.Length - 1)];
                    placed.Family = family;
                    placed.Frame = DoomSprites.FindFrame(ActiveWad.File, family);
                }
                else if (tool == Tool.Enemy) break;
                if (Edit(() => Map.Sprites.Add(placed)))
                {
                    ChangeTool(Tool.Select);
                    selected = new(Kind.Sprite, Map.Sprites.Count - 1);
                }
                break;
            default:
                liftPanel = false;
                Face = null;
                selected = hover;
                dragging = selected.Kind is Kind.Vertex or Kind.Sprite;
                press = mouse;
                break;
        }
    }
}

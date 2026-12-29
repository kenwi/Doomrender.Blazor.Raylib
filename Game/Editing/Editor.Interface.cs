using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

public sealed partial class Editor
{
    private static readonly Color Ink = new(14, 19, 25, 255);
    private static readonly Color Surface = new(23, 30, 39, 255);
    private static readonly Color Raised = new(34, 44, 55, 255);
    private static readonly Color Line = new(52, 66, 79, 255);
    private static readonly Color Text = new(229, 234, 236, 255);
    private static readonly Color Muted = new(150, 169, 184, 255);
    private static readonly Color Amber = new(255, 183, 78, 255);
    private static readonly Color Aqua = new(92, 220, 213, 255);
    private static readonly string[] Materials = Palette.Materials;
    private static readonly string[] MaterialLabels = Palette.Materials.Select((name, i) => $"{i}  {name}").ToArray();
    private static readonly string[] Images = Palette.Images;
    private bool liftPanel;

    private static void Label(string value, int x, int y, Color color, int size = 16) =>
        R.DrawText(value, x, y, size, color);

    private void DrawSpritePreview(string? frame, int top, int limit)
    {
        top += 8;
        if (limit - top < 64) return;
        SpritePreview.Draw(frame, new Rectangle(CanvasWidth + 18, top, Panel - 36, limit - top));
    }

    // Input and drawing walk the same layout, so hit boxes follow the rendered controls.
    private void Interface(bool draw)
    {
        bool Button(int left, int top, int width, string title, bool active = false, bool enabled = true)
        {
            bool hot = enabled && mouse.X >= left && mouse.X < left + width &&
                       mouse.Y >= top && mouse.Y < top + 32;
            if (!draw) return hot;
            R.DrawRectangle(left, top, width, 32, active ? Amber : hot ? Line : Raised);
            if (hot) R.DrawRectangle(left, top + 30, width, 2, Amber);
            Label(title, left + (width - R.MeasureText(title, 16)) / 2, top + 8,
                !enabled ? Muted : active ? Ink : Text);
            return false;
        }

        if (draw)
        {
            if (!Quiet)
            {
                R.DrawRectangle(0, 0, Width, Header, Surface);
                R.DrawRectangle(0, Header - 1, Width, 1, Line);
                R.DrawRectangle(18, 16, 4, 28, Amber);
                Label("DOOMRENDER", 32, 11, Text, 18);
                var title = DocumentName.Length > 15 ? DocumentName[..13] + ".." : DocumentName;
                Label(title + (Modified ? " *" : ""),32,33,Amber,14);
            }
            R.DrawRectangle(CanvasWidth, Header, Panel, Height - Header, Surface);
            R.DrawRectangle(CanvasWidth, Header, 1, Height - Header, Line);
        }
        if (!Quiet)
        {
            if (Button(184, 14, 72, "V Select", tool == Tool.Select)) ChangeTool(Tool.Select);
            if (Button(260, 14, 68, "D Draw", tool == Tool.Draw)) ChangeTool(Tool.Draw);
            if (Button(332, 14, 70, "B Sprite", tool == Tool.Sprite)) ChangeTool(Tool.Sprite);
            if (Button(406, 14, 78, "N Enemies", tool == Tool.Enemy)) ChangeTool(Tool.Enemy);
            if (Button(488, 14, 52, "Grid", grid)) grid = !grid;
            if (Button(544, 14, 40, "Fit")) Frame();
            if (Button(588, 14, 52, "Undo", enabled: draft.Count > 0 || undo.Count > 0)) Undo();
            if (Button(644, 14, 52, "Redo", enabled: redo.Count > 0)) History(redo, undo);
            if (Button(700, 14, 60, "Split", Split)) ToggleSplit();
            if (Button(764, 14, 68, "L Light", Lighting)) ToggleLighting();
            if (Button(Width - 390, 14, 72, "New")) NewRequested = true;
            if (Button(Width - 312, 14, 72, "Maps")) LibraryRequested = true;
            if (Button(Width - 234, 14, 72, "Save")) SaveAsRequested = true;
            if (Button(Width - 156, 14, 62, "P Fly")) PreviewRequested = true;
            if (Button(Width - 88, 14, 78, "R Play", true)) PlayRequested = true;
            if (!draw && mouse.Y < Header) return;

            int footerTop = Height - Footer;
            if (draw) R.DrawRectangle(0, footerTop, Width, Footer, Surface);
            if (Button(8, footerTop + 3, 30, "-", enabled: gridSize > MinGrid)) ResizeGrid(finer: true);
            bool snapping = grid && !Shift;
            if (Button(42, footerTop + 3, 116, $"{(snapping ? "SNAP" : "FREE")}  {gridSize:0.###}", snapping))
                grid = !grid;
            if (Button(162, footerTop + 3, 30, "+", enabled: gridSize < MaxGrid)) ResizeGrid(finer: false);
            if (!draw && mouse.Y >= footerTop) return;
        }

        int bottom = Height - Footer;

        int x = CanvasWidth + 18, y = Header + 86;
        const int span = Panel - 36;
        void Note(string note, bool highlight = false)
        {
            if (draw) Label(note, x, y, highlight ? Amber : Muted, 15);
            y += 26;
        }
        void ActionRow(string title, Action action, bool active = false)
        {
            if (Button(x, y, span, title, active)) action();
            y += 42;
        }
        void Step(string title, string value, Action<int> adjust)
        {
            if (draw)
            {
                Label(title, x, y + 8, Muted);
                Label(value, x + 169 - R.MeasureText(value, 16) / 2, y + 8, Text);
            }
            if (Button(x + 94, y, 30, "-")) adjust(-1);
            if (Button(x + span - 30, y, 30, "+")) adjust(1);
            y += 42;
        }
        void Number(string name, float value, Action<float> set, float amount = .25f) =>
            Step(name, $"{value:0.##}", d => Edit(() => set(value + d * amount)));
        void Choice(string name, string[] options, int value, Action<int> set) =>
            Step(name, options[value], d => set((value + d + options.Length) % options.Length));

        if (draw)
        {
            Label("INSPECTOR", x, Header + 16, Amber, 14);
            string title = tool switch
            {
                Tool.Draw => "Draw or split",
                Tool.Sprite => "Place sprite",
                Tool.Enemy => "Place enemy",
                _ when Face is { } face => face.Kind switch
                {
                    FaceKind.Floor => $"Floor  S{face.Sector:00}",
                    FaceKind.Ceiling => $"Ceiling  S{face.Sector:00}",
                    _ => $"Wall  {face.A} : {face.B}"
                },
                _ => selected.Kind switch
                {
                    Kind.None => "Map overview",
                    Kind.Edge => $"Edge {selected.Edge.A} : {selected.Edge.B}",
                    Kind.Sector when liftPanel => $"Lift / Sector {selected.Id:00}",
                    _ => $"{selected.Kind} {selected.Id:00}"
                }
            };
            Label(title, x, Header + 39, Text, 22);
            R.DrawRectangle(x, Header + 71, span, 1, Line);
        }
        if (tool == Tool.Draw)
        {
            Note($"{draft.Count} corners placed", true);
            Note("Click to add a corner.");
            Note("Reuse vertices to join rooms.");
            Note("Link corners across a room");
            Note("to split it into two sectors.");
            Note("Click first corner to close.");
            y += 10;
            ActionRow("Enter   Close sector", ClosePolygon, true);
            ActionRow("Cancel", () => ChangeTool(Tool.Select));
        }
        else if (tool is Tool.Sprite or Tool.Enemy)
        {
            var families = PlaceFamilies;
            if (families.Length > 0)
            {
                PlacePick = Math.Clamp(PlacePick, 0, families.Length - 1);
                Step(tool == Tool.Enemy ? "Enemy" : "Sprite", families[PlacePick], d =>
                    PlacePick = (PlacePick + d + families.Length) % families.Length);
            }
            else if (tool == Tool.Enemy) Note("Load a WAD with enemy sprites.");
            else Choice("Image", Images, image, id => image = id);
            Note("Click on the map to place.");
            if (draw && families.Length > 0 && ActiveWad.File != null)
            {
                string family = families[Math.Clamp(PlacePick, 0, families.Length - 1)];
                DrawSpritePreview(DoomSprites.FindFrame(ActiveWad.File, family), y, bottom - 110);
            }
        }
        else if (Face is { } face)
        {
            Note($"Sector {face.Sector:00}", true);
            if (FaceTextures.Length > 0)
                Step("Texture", FaceTextureName ?? FaceTextures[0], d => SetFaceTexture(StepName(FaceTextures, FaceTextureName, d)));
            else Choice("Texture", MaterialLabels, FaceMaterial, SetFaceMaterial);
            Step("Offset X", $"{FaceOffsetX:0.###}", d => SetFaceOffset(FaceOffsetX + d * .125f, FaceOffsetY));
            Step("Offset Y", $"{FaceOffsetY:0.###}", d => SetFaceOffset(FaceOffsetX, FaceOffsetY + d * .125f));
            ActionRow("Reset offsets", () => SetFaceOffset(0, 0));
            Note("Align the texture on this face.");
        }
        else switch (selected.Kind)
        {
            case Kind.Sector:
                var s = Map.Sectors[selected.Id];
                if (liftPanel)
                {
                    ActionRow("Back to sector", () => liftPanel = false);
                    if (s.Lift is not { } lift)
                    {
                        ActionRow("Enable lift", () => Edit(() => s.Lift = new LiftSettings(-2)),true);
                        Note("Space activates the floor.");
                        break;
                    }
                    ActionRow(lift.Travel > 0 ? "Direction: UP" : "Direction: DOWN",
                        () => Edit(() => s.Lift = lift with { Travel = -lift.Travel }),true);
                    Step("Travel",$"{Math.Abs(lift.Travel):0.##}",d => Edit(() => s.Lift = lift with
                    {
                        Travel = Math.Sign(lift.Travel) * Math.Max(.25f,Math.Abs(lift.Travel) + d * .25f)
                    }));
                    Note($"Floor: {s.Floor:0.##}  to  {s.Floor+lift.Travel:0.##}",true);
                    ActionRow(lift.ReturnDelay == null ? "Auto return: OFF" : "Auto return: ON",
                        () => Edit(() => s.Lift = lift with { ReturnDelay = lift.ReturnDelay == null ? 3 : null }),
                        lift.ReturnDelay != null);
                    if (lift.ReturnDelay is float delay)
                        Step("Wait (s)",$"{delay:0.##}",d => Edit(() =>
                            s.Lift = lift with { ReturnDelay = Math.Max(0,delay + d * .5f) }));
                    else Note("Space again to return.");
                    ActionRow("Disable lift", () => Edit(() => s.Lift = null));
                    break;
                }
                Number("Floor", s.Floor, v => s.Floor = v);
                Number("Ceiling", s.Ceiling, v => s.Ceiling = v);
                Step("Light", $"{s.Light}", d => Edit(() => s.Light = Math.Clamp(s.Light + d * 16, 0, 255)));
                ActionRow(s.Sky ? "Sky   ON" : "Sky   OFF", () => Edit(() => s.Sky = !s.Sky), s.Sky);
                Note("MATERIALS", true);
                Choice("Walls", MaterialLabels, s.WallMaterial, v => Edit(() => Faces.PaintWalls(s, v)));
                Choice("Floor", MaterialLabels, s.FloorMaterial, v => Edit(() => { s.FloorMaterial = v; s.FloorTexture = null; }));
                Choice("Ceiling", MaterialLabels, s.CeilingMaterial, v => Edit(() => { s.CeilingMaterial = v; s.CeilingTexture = null; }));
                ActionRow(s.Lift == null ? "Lift settings" : $"Lift: {s.Lift.Travel:+0.##;-0.##} units",
                    () => liftPanel = true, s.Lift != null);
                ActionRow("Delete sector", DeleteSelection);
                break;
            case Kind.Edge:
                var edge = selected.Edge;
                var a = Map.Vertices[edge.A];
                var b = Map.Vertices[edge.B];
                bool shared = Map.Owners(edge).Count() == 2;
                Note($"{(shared ? "Shared" : "Exterior")}  /  {(a - b).Length():0.##} units");
                ActionRow(SnapInsertion ? "Split near midpoint" : "Split at midpoint", () => SplitEdge(edge, (a + b) / 2));
                ActionRow(snapInsertions ? "Snap inserts: ON" : "Snap inserts: OFF",
                    () => snapInsertions = !snapInsertions, snapInsertions);
                Note("I   Insert    Shift+I   Free");
                y += 12;
                if (!shared) Note("Doors and windows need a join.");
                else if (Map.DoorAt(edge) is { } door)
                {
                    int index = Map.Doors.IndexOf(door);
                    Note("SPLIT DOOR", true);
                    Step("Depth", $"{door.Depth:0.###}", d =>
                        Edit(() => Map.Doors[index] = door with { Depth = door.Depth + d * .125f }));
                    Note("Stand close and press Space.");
                    ActionRow("Remove door", DeleteSelection);
                }
                else if (Map.Opening(edge) is { } w)
                {
                    int index = Map.Windows.IndexOf(w);
                    Note("WINDOW", true);
                    Number("Sill", w.Sill, v => Map.Windows[index] = w with { Sill = v }, .1f);
                    Number("Lintel", w.Lintel, v => Map.Windows[index] = w with { Lintel = v }, .1f);
                    float depth = WindowFrame.Resolve(Map,w).Depth;
                    Step("Depth", $"{depth:+0.###;-0.###;0}", d =>
                        Edit(() => Map.Windows[index] = w with { Depth = depth + d * .125f }));
                    ActionRow(w.Depth == null ? "Auto depth: ON" : "Reset to auto depth",
                        () => { if (w.Depth != null) Edit(() => Map.Windows[index] = w with { Depth = null }); },
                        w.Depth == null);
                    ActionRow("Remove window", DeleteSelection);
                }
                else
                {
                    ActionRow("Add window", () => ToggleWindow(edge), true);
                    ActionRow("Add door", () => Edit(() => Map.Doors.Add(new Door(edge.A,edge.B))));
                }
                break;
            case Kind.Vertex:
                var p = Map.Vertices[selected.Id];
                Note($"X  {p.X:0.##}      Y  {p.Y:0.##}", true);
                Note("Drag to move this corner.");
                Note("Drop on a vertex to join.");
                ActionRow("Delete vertex", DeleteSelection);
                break;
            case Kind.Sprite:
                var sprite = Map.Sprites[selected.Id];
                if (WadCatalog.Sprites.Length > 0)
                    Step("Sprite", sprite.Family ?? sprite.Frame?[..Math.Min(4, sprite.Frame.Length)] ?? "none",
                        d => SetSpriteFamily(sprite, d));
                if (!string.IsNullOrEmpty(sprite.Frame))
                {
                    if (SpriteCycles(sprite).Length > 0)
                    {
                        Step("Cycle", CycleLabel(sprite), d => CycleSequence(sprite, d));
                        Step("Speed", SpeedLabel, AdjustSpeed);
                        ActionRow(PlayingCycle ? "Stop" : "Play", () => ToggleCycle(sprite), PlayingCycle);
                    }
                    Step("Frame", FrameLabel(sprite), d => CycleAnimation(sprite, d));
                }
                else if (WadCatalog.Sprites.Length == 0)
                    Choice("Image", Images, sprite.Image, v => Edit(() => sprite.Image = v));
                Number("Offset X", sprite.OffsetX, v => sprite.OffsetX = v, .1f);
                Number("Offset Y", sprite.OffsetY, v => sprite.OffsetY = v, .1f);
                Number("Elevation", sprite.Elevation, v => sprite.Elevation = v, .1f);
                Note("Drag marker to reposition.");
                ActionRow("Delete sprite", DeleteSelection);
                if (draw) DrawSpritePreview(LiveFrame ?? sprite.Frame, y, bottom - 110);
                break;
            default:
                Note($"{Map.Sectors.Count} sectors     {Map.Vertices.Count} vertices");
                Note($"{Map.Sprites.Count} sprites      {Map.Windows.Count} window{(Map.Windows.Count == 1 ? "" : "s")}");
                y += 18;
                Note("SELECT TO EDIT", true);
                Note("Interior   /   heights, surfaces");
                Note("Edge       /   split, window, door");
                Note("Corner    /   drag to reshape");
                Note("Sprite     /   image, offsets");
                Note("3D face    /   texture, offsets");
                y += 14;
                Note("LINE KEY", true);
                if (draw)
                    foreach (var (color, name) in new[] { (Muted, "Wall"), (Aqua, "Shared"), (Amber, "Window"), (DoorColor, "Door") })
                    {
                        R.DrawRectangle(x, y + 6, 30, 3, color);
                        Label(name, x + 42, y, Text, 15);
                        y += 25;
                    }
                break;
        }
        if (!draw || Quiet) return;
        R.DrawRectangle(x, bottom - 98, span, 1, Line);
        Label("NAVIGATION", x, bottom - 82, Amber, 14);
        Label("Wheel   Zoom     RMB   Pan", x, bottom - 56, Text, 15);
        Label("Shift   Free     Esc   Cancel", x, bottom - 32, Text, 15);
        var pos = Target();
        Label(InCanvas ? $"X {pos.X:0.###}    Y {pos.Y:0.###}" : "MAP", 204, bottom + 11, Text, 15);
        string hint = dragging ? "Release to apply   /   Esc to cancel" : tool switch
        {
            Tool.Draw => "Enter   Close     Backspace   Remove last     Esc   Cancel",
            Tool.Sprite => "Click   Place sprite     Esc   Cancel",
            Tool.Enemy => "Click   Place enemy     Esc   Cancel",
            _ => "Drag   Vertex or sprite     I   Split edge     Del   Remove"
        };
        Label(Split ? "Tab   Split      Arrows   Pan" : hint, 404, bottom + 11, Muted);
        Label(Split ? "Click 3D face    WASD / QE    Right drag   Look    Home   Reset" :
            "M   Maps     F2   Next map", Split ? CanvasWidth + Panel - 24 : x, bottom + 11, Text, 15);
    }

    public bool ResumeLookRequested { get; private set; }

    public void FaceInterface(bool draw, bool fly)
    {
        ResumeLookRequested = false;
        int x = Width - Panel + 18, y = 86;
        const int span = Panel - 36;
        bool Button(int left, int top, int width, string title, bool active = false)
        {
            bool hot = mouse.X >= left && mouse.X < left + width && mouse.Y >= top && mouse.Y < top + 32;
            if (!draw) return hot;
            R.DrawRectangle(left, top, width, 32, active ? Amber : hot ? Line : Raised);
            if (hot) R.DrawRectangle(left, top + 30, width, 2, Amber);
            Label(title, left + (width - R.MeasureText(title, 16)) / 2, top + 8, active ? Ink : Text);
            return false;
        }
        void Note(string note, bool highlight = false)
        {
            if (draw) Label(note, x, y, highlight ? Amber : Muted, 15);
            y += 26;
        }
        void ActionRow(string title, Action action, bool active = false)
        {
            if (Button(x, y, span, title, active)) action();
            y += 42;
        }
        void Step(string title, string value, Action<int> adjust)
        {
            if (draw)
            {
                Label(title, x, y + 8, Muted);
                Label(value, x + 169 - R.MeasureText(value, 16) / 2, y + 8, Text);
            }
            if (Button(x + 94, y, 30, "-")) adjust(-1);
            if (Button(x + span - 30, y, 30, "+")) adjust(1);
            y += 42;
        }

        if (draw)
        {
            R.DrawRectangle(Width - Panel, 0, Panel, Height, Surface);
            R.DrawRectangle(Width - Panel, 0, 1, Height, Line);
            Label("FACE", x, 16, Amber, 14);
            string title = Face is not { } face ? "No face selected" : face.Kind switch
            {
                FaceKind.Floor => $"Floor  S{face.Sector:00}",
                FaceKind.Ceiling => $"Ceiling  S{face.Sector:00}",
                _ => $"Wall  {face.A} : {face.B}"
            };
            Label(title, x, 39, Text, 22);
            R.DrawRectangle(x, 71, span, 1, Line);
        }
        if (Face is { } selectedFace)
        {
            Note($"Sector {selectedFace.Sector:00}", true);
            if (FaceTextures.Length > 0)
                Step("Texture", FaceTextureName ?? FaceTextures[0], d => SetFaceTexture(StepName(FaceTextures, FaceTextureName, d)));
            else Step("Texture", MaterialLabels[FaceMaterial], d =>
                SetFaceMaterial((FaceMaterial + d + Materials.Length) % Materials.Length));
            Step("Offset X", $"{FaceOffsetX:0.###}", d => SetFaceOffset(FaceOffsetX + d * .125f, FaceOffsetY));
            Step("Offset Y", $"{FaceOffsetY:0.###}", d => SetFaceOffset(FaceOffsetX, FaceOffsetY + d * .125f));
            ActionRow("Reset offsets", () => SetFaceOffset(0, 0));
            Note("Align the texture on this face.");
        }
        else Note("Click a wall, floor or ceiling.");
        if (fly)
        {
            y += 12;
            ActionRow("Look", () => ResumeLookRequested = true, true);
            Note("Click   Select face or sprite");
            Note("WASD    Fly     Q/E  Height");
            Note("Ctrl+Z  Undo");
        }
    }

    public void SpriteInterface(bool draw, bool fly)
    {
        ResumeLookRequested = false;
        int x = Width - Panel + 18, y = 86;
        const int span = Panel - 36;
        bool Button(int left, int top, int width, string title, bool active = false)
        {
            bool hot = mouse.X >= left && mouse.X < left + width && mouse.Y >= top && mouse.Y < top + 32;
            if (!draw) return hot;
            R.DrawRectangle(left, top, width, 32, active ? Amber : hot ? Line : Raised);
            if (hot) R.DrawRectangle(left, top + 30, width, 2, Amber);
            Label(title, left + (width - R.MeasureText(title, 16)) / 2, top + 8, active ? Ink : Text);
            return false;
        }
        void Note(string note, bool highlight = false)
        {
            if (draw) Label(note, x, y, highlight ? Amber : Muted, 15);
            y += 26;
        }
        void ActionRow(string title, Action action, bool active = false)
        {
            if (Button(x, y, span, title, active)) action();
            y += 42;
        }
        void Step(string title, string value, Action<int> adjust)
        {
            if (draw)
            {
                Label(title, x, y + 8, Muted);
                Label(value, x + 169 - R.MeasureText(value, 16) / 2, y + 8, Text);
            }
            if (Button(x + 94, y, 30, "-")) adjust(-1);
            if (Button(x + span - 30, y, 30, "+")) adjust(1);
            y += 42;
        }

        if (draw)
        {
            R.DrawRectangle(Width - Panel, 0, Panel, Height, Surface);
            R.DrawRectangle(Width - Panel, 0, 1, Height, Line);
            Label("SPRITE", x, 16, Amber, 14);
            string title = SelectedSprite is { } id ? $"Sprite {id:00}" : "No sprite selected";
            Label(title, x, 39, Text, 22);
            R.DrawRectangle(x, 71, span, 1, Line);
        }
        if (SelectedSprite is { } index && (uint)index < (uint)Map.Sprites.Count)
        {
            var sprite = Map.Sprites[index];
            if (WadCatalog.Sprites.Length > 0)
                Step("Sprite", sprite.Family ?? sprite.Frame?[..Math.Min(4, sprite.Frame.Length)] ?? "none",
                    d => SetSpriteFamily(sprite, d));
            if (!string.IsNullOrEmpty(sprite.Frame))
            {
                Note(sprite.Family ?? sprite.Frame[..Math.Min(4, sprite.Frame.Length)], true);
                if (SpriteCycles(sprite).Length > 0)
                {
                    Step("Cycle", CycleLabel(sprite), d => CycleSequence(sprite, d));
                    Step("Speed", SpeedLabel, AdjustSpeed);
                    ActionRow(PlayingCycle ? "Stop" : "Play", () => ToggleCycle(sprite), PlayingCycle);
                }
                Step("Frame", FrameLabel(sprite), d => CycleAnimation(sprite, d));
            }
            Note($"X  {sprite.Position.X:0.##}      Y  {sprite.Position.Y:0.##}");
            if (draw) DrawSpritePreview(LiveFrame ?? sprite.Frame, y, Height - 24);
        }
        else Note("Click an enemy sprite.");
        if (fly)
        {
            y += 12;
            ActionRow("Look", () => ResumeLookRequested = true, true);
            Note("Click   Select face or sprite");
            Note("WASD    Fly     Q/E  Height");
            Note("Ctrl+Z  Undo");
        }
    }
}

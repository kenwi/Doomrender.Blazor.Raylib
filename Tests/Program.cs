using Doomrender;
using Raylib_cs;
using System.Numerics;

static void Check(bool result, string name)
{
    if (!result) throw new Exception(name);
    Console.WriteLine($"PASS  {name}");
}

var sample = Level.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Courtyard.json")));
var json = sample.Json();
Check(Level.Parse(json).Json() == json, "Courtyard round trip");
var edge = new Edge(4,3);
Check(sample.Owners(edge).Count() == 2 && sample.Opening(edge)!.Sill == 0.85f, "Shared window");
var room = sample.Sectors[0];
var yard = sample.Sectors[1];
var hall = sample.Sectors[2];
Check(WallSpans.For(room,yard,sample.Opening(edge)).SequenceEqual(
    [new WallSpan(0,.85f),new WallSpan(3.25f,4.5f)]), "Window from room");
Check(WallSpans.For(yard,room,sample.Opening(edge)).SequenceEqual(
    [new WallSpan(-.5f,.85f),new WallSpan(3.25f,5)]), "Window from yard");
Check(WallSpans.For(room,hall).SequenceEqual(
    [new WallSpan(0,.5f),new WallSpan(3.5f,4.5f)]), "Step and upper wall");
Check(!WallSpans.For(hall,room).Any(), "Open side of step");
Check(!WallSpans.For(yard,new Sector { Sky=true,Floor=-.5f,Ceiling=2 }).Any(), "Continuous sky");
Check(WallSpans.For(room,null).Single() == new WallSpan(0,4.5f), "Outer wall");
var sprite = sample.Sprites[0];
var anchor = sprite.Position;
sprite.OffsetX = -0.5f;
sprite.OffsetY = 0.25f;
var saved = Level.Parse(sample.Json()).Sprites[0];
Check(saved.Position == anchor && saved.OffsetX == -0.5f && saved.OffsetY == 0.25f, "Sprite alignment independent of anchor");
sample.Sectors[0].FloorOffsetX = 0.5f;
sample.Sectors[0].CeilingOffsetY = -0.25f;
sample.Sectors[0].WallFaces = [new WallFace { A = 0, B = 1, Material = 4, OffsetX = 0.25f, OffsetY = 0.5f }];
var painted = Level.Parse(sample.Json());
Check(painted.Sectors[0].FloorOffsetX == 0.5f && painted.Sectors[0].CeilingOffsetY == -0.25f &&
    painted.Sectors[0].WallFaces is [{ Material: 4, OffsetX: 0.25f, OffsetY: 0.5f }], "Face texture offsets round trip");
var paintCopy = painted.Copy();
paintCopy.Sectors[0].WallFaces![0].OffsetX = 1;
Check(painted.Sectors[0].WallFaces![0].OffsetX == 0.25f, "Independent wall face snapshot");
Reject("Unknown wall face material", m => m.Sectors[0].WallFaces = [new WallFace { A = 0, B = 1, Material = 99 }]);
Reject("Wall face off the sector", m => m.Sectors[0].WallFaces = [new WallFace { A = 0, B = 2, Material = 1 }]);
Reject("Invalid floor offset", m => m.Sectors[0].FloorOffsetX = 20000);
var pickRoom = new Level
{
    Vertices = [new(0,0), new(4,0), new(4,4), new(0,4)],
    Sectors = [new Sector { Loop = [0,1,2,3], Ceiling = 3 }]
};
Geometry.Validate(pickRoom);
var wallHit = FacePicker.Pick(pickRoom, new Ray { Position = new(2,1.5f,2), Direction = new(0,0,-1) });
Check(wallHit == FaceId.Wall(0, new Edge(0,1)), "Pick the facing wall");
var floorHit = FacePicker.Pick(pickRoom, new Ray { Position = new(2,1.5f,2), Direction = new(0,-1,0) });
Check(floorHit == FaceId.Floor(0), "Pick the floor");
var ceilingHit = FacePicker.Pick(pickRoom, new Ray { Position = new(2,1.5f,2), Direction = new(0,1,0) });
Check(ceilingHit == FaceId.Ceiling(0), "Pick the ceiling");
var yardWall = WallSides.All(sample).Single(s => s.Sector == 1 && s.Edge == new Edge(3,4));
Check(yardWall.A == sample.Vertices[4] && yardWall.B == sample.Vertices[3] ||
    yardWall.A == sample.Vertices[3] && yardWall.B == sample.Vertices[4],
    "Window wall highlight uses the selected edge");
Check(WallSpans.For(yardWall.Room, yardWall.Neighbor, yardWall.Window).SequenceEqual(
    [new WallSpan(-.5f,.85f), new WallSpan(3.25f,5)]), "Yard window spans stay on the step");
var framed = WallSides.All(sample).Single(s => s.Edge == new Edge(3,4) && s.HasFrame);
Check(framed.Faces().Count() == 6 && framed.Caps().Count() == 2, "Window highlight follows the frame");

var concave = new Level {
    Vertices = [new(0,0),new(1,0),new(3,0),new(3,1),new(1,1),new(1,3),new(0,3)],
    Sectors = [new Sector { Loop = [0,1,2,3,4,5,6] }]
};
var sector = concave.Sectors[0];
for (int pass = 0; pass < 2; pass++)
{
    Geometry.Validate(concave);
    float area = 0;
    foreach (var (a,b,c) in Geometry.Triangles(concave,sector))
    {
        var u = b-a;
        var v = c-a;
        var signed = (u.X*v.Y-u.Y*v.X)/2;
        if (signed <= 0 || !Geometry.Contains(concave,sector,(a+b+c)/3))
            throw new Exception("Bad triangle winding or location");
        area += signed;
    }
    Check(area == 5, $"Concave polygon with collinear split, winding {pass}");
    sector.Loop.Reverse();
}

void Reject(string name, Action<Level> edit)
{
    var copy = Level.Parse(json);
    edit(copy);
    try { Level.Parse(copy.Json()); }
    catch (InvalidDataException) { Check(true,name); return; }
    throw new Exception($"Accepted {name}");
}
Reject("Empty height interval", m => m.Sectors[0].Ceiling = 0);
Reject("Inverted window", m => m.Windows[0] = new Window(3,4,3,2));
Reject("Door on window", m => m.Doors.Add(new Door(3,4)));
Reject("Door on exterior wall", m => m.Doors.Add(new Door(0,1)));
Reject("Flat door", m => m.Doors.Add(new Door(5,6) { Depth = 0 }));
Reject("Missing vertex", m => m.Sectors[0].Loop[1] = 999);
Reject("Self intersection", m => m.Vertices[1] = new Vector2(-7,8));
Reject("Duplicate sector", m => m.Sectors.Add(m.Sectors[0]));
Reject("Nested sector", m => {
    int n = m.Vertices.Count;
    m.Vertices.AddRange([new(-9,0),new(-8,0),new(-8,1)]);
    m.Sectors.Add(new Sector {Loop = [n,n+1,n+2]});
});
Reject("Unsupported version", m => m.Version++);
Reject("Invalid sector brightness", m => m.Sectors[0].Light = 256);
Reject("Lift intersects ceiling", m => m.Sectors[2].Lift = new LiftSettings(2));
Reject("Lift intersects sill", m => m.Sectors[0].Lift = new LiftSettings(1));
Reject("Negative lift delay", m => m.Sectors[0].Lift = new LiftSettings(-1,-1));
var snapshot = sample.Copy();
snapshot.Sectors[0].Light = 64;
snapshot.Sectors[0].Loop.Reverse();
Check(sample.Sectors[0].Light == 192 && sample.Sectors[0].Loop[0] == 0, "Independent undo snapshot");
Check(Level.Parse(snapshot.Json()).Sectors[0].Light == 64, "Sector brightness round trip");
var editor = new Editor(sample);
Check(editor.Snap(new(.64f,-.64f)) == new Vector2(.5f,-.5f), "Default half-unit grid");
Check(editor.InsertionPoint(edge,new(-2.1f,.64f),true) == new Vector2(-2,.5f), "Insert on the active grid");
Check(editor.InsertionPoint(new Edge(0,1),new(-11.4f,-4.6f),true) == new Vector2(-11.5f,-4.5f),
    "Grid insertion preserves a diagonal edge");
editor.ResizeGrid(finer:true);
Check(editor.InsertionPoint(edge,new(-2.1f,.64f),true) == new Vector2(-2,.75f), "Insertion follows grid changes");
Check(editor.InsertionPoint(edge,new(-2.1f,.64f),false) is { } free && Math.Abs(free.Y-.64f)<.0001f,
    "Free insertion ignores snapping");
Check(editor.Snap(new(.64f,-.64f)) == new Vector2(.75f,-.75f), "Quarter-unit grid");
for (int i = 0; i < 10; i++) editor.ResizeGrid(finer:true);
Check(editor.Snap(new(.64f,-.64f)) == new Vector2(.625f,-.625f), "Minimum eighth-unit grid");
for (int i = 0; i < 10; i++) editor.ResizeGrid(finer:false);
Check(editor.InsertionPoint(new Edge(1,2),new(-6,-6),true) == new Vector2(-8,-6) &&
    editor.InsertionPoint(new Edge(2,3),new(-2,-4),true) == null, "Coarse grid skips endpoints and unsplittable edges");
Check(editor.Snap(new(9,-9)) == new Vector2(8,-8) && !editor.Modified, "Maximum grid leaves map unmodified");
var split = new Editor(new Level
{
    Vertices = [new(0,0),new(8,0),new(8,6),new(8,8),new(0,8),new(0,6)],
    Sectors = [new Sector { Loop = [0,1,2,3,4,5], Floor = 1, Ceiling = 7, Sky = true,
        Light = 144, WallMaterial = 4, FloorMaterial = 3, CeilingMaterial = 8 }]
});
var original = split.Map.Json();
split.DrawPoint(new(0,6));
split.DrawPoint(new(8,6));
Check(split.Map.Sectors.Count == 2 && split.Map.Owners(new Edge(2,5)).Count() == 2 &&
    split.Map.Sectors.All(s => s.Floor == 1 && s.Ceiling == 7 && s.Sky && s.Light == 144 &&
        s.WallMaterial == 4 && s.FloorMaterial == 3 && s.CeilingMaterial == 8), "Straight split inherits sector properties");
split.Map.Sectors[1].Floor = 2;
Check(split.Map.Sectors[0].Floor == 1, "Split heights are independent");
split.Undo();
Check(split.Map.Json() == original, "Undo straight split");
split.Map.Sectors[0].WallFaces = [new WallFace { A = 0, B = 1, Material = 7, OffsetX = 0.5f }];
split.DrawPoint(new(0,6));
split.DrawPoint(new(8,6));
Check(Faces.WallPaint(split.Map.Sectors[0], new Edge(0,1)) is { Material: 7, OffsetX: 0.5f } &&
    split.Map.Sectors[1].WallFaces == null, "Sector split keeps wall paint on the original edge");
Faces.SplitWall(split.Map.Sectors[0], new Edge(0,1), 6);
Check(Faces.WallPaint(split.Map.Sectors[0], new Edge(0,6)) is { Material: 7, OffsetX: 0.5f } &&
    Faces.WallPaint(split.Map.Sectors[0], new Edge(1,6)) is { Material: 7, OffsetX: 0.5f },
    "Edge split copies wall paint onto both segments");
split.Undo();
split.Map.Sectors[0].WallFaces = null;
split.DrawPoint(new(8,6));
split.DrawPoint(new(6,4));
split.DrawPoint(new(2,5));
split.DrawPoint(new(0,6));
Check(split.Map.Vertices.Count == 8 && split.Map.Sectors.Count == 2 &&
    split.Map.Owners(new Edge(6,7)).Count() == 2, "Angled split shares intermediate vertices");
split.Undo();
Check(split.Map.Json() == original, "One undo removes every bend");
split.DrawPoint(new(0,0));
split.DrawPoint(new(8,0));
split.DrawPoint(new(4,-3));
split.DrawPoint(new(0,0));
Check(split.Map.Sectors.Count == 2 && split.Map.Owners(new Edge(0,1)).Count() == 2,
    "Following a boundary still draws an adjoining room");
MovementChecks.Run();
LibraryChecks.Run();
WorldChecks.Run();

if (args.Contains("--audio"))
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
    Raylib.InitWindow(64, 64, "audio");
    Raylib.InitAudioDevice();
    Speaker.Engage();
    Speaker.StartMusic("D_RUNNIN");
    Console.WriteLine($"music {(Speaker.MusicOn ? "on" : "off")} after {clock.ElapsedMilliseconds} ms, device {Raylib.IsAudioDeviceReady()}");
    Speaker.Play("PISTOL", System.Numerics.Vector2.Zero, System.Numerics.Vector2.Zero, 0);
    for (int i = 0; i < 10; i++)
    {
        Speaker.Update();
        Raylib.PollInputEvents();
    }
    Speaker.Stop();
    Raylib.CloseAudioDevice();
    Raylib.CloseWindow();
    return;
}

if (args.Contains("--fullscreen")) DesktopCheck.Run();

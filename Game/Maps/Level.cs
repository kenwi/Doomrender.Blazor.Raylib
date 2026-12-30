using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Doomrender;

public sealed class Level
{
    [JsonRequired] public int Version { get; set; } = 1;
    [JsonRequired] public List<Vector2> Vertices { get; set; } = [];
    [JsonRequired] public List<Sector> Sectors { get; set; } = [];
    public List<Window> Windows { get; set; } = [];
    public List<Door> Doors { get; set; } = [];
    public List<Sprite> Sprites { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SpawnPoint? Spawn { get; set; }
    // Linedefs that let a sound through once and stop it the second time.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Edge>? SoundStops { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Music { get; set; }

    public string Json() => JsonSerializer.Serialize(this, MapJson.Default.Level);
    public Level Copy() => new()
    {
        Version = Version,
        Vertices = [.. Vertices],
        Sectors = Sectors.Select(s => s with
        {
            Loop = [.. s.Loop],
            WallFaces = s.WallFaces?.Select(w => w.Clone()).ToList()
        }).ToList(),
        Windows = [.. Windows],
        Doors = [.. Doors],
        Sprites = Sprites.Select(s => s with { }).ToList(),
        Spawn = Spawn,
        SoundStops = SoundStops?.ToList(),
        Music = Music
    };
    public static Level Parse(string text)
    {
        var map = JsonSerializer.Deserialize(text, MapJson.Default.Level)
            ?? throw new InvalidDataException("Missing map");
        Geometry.Validate(map);
        return map;
    }

    public IEnumerable<Sector> Owners(Edge edge) => Sectors.Where(s => s.Edges.Contains(edge));
    public Window? Opening(Edge edge) => Windows.Find(w => w.Edge == edge);
    public Door? DoorAt(Edge edge) => Doors.Find(d => d.Edge == edge);
}

public readonly record struct Edge
{
    public int A { get; }
    public int B { get; }
    public Edge(int a, int b) => (A, B) = (Math.Min(a,b), Math.Max(a,b));
}

public sealed record Sector
{
    [JsonRequired] public List<int> Loop { get; set; } = [];
    public float Floor { get; set; }
    public float Ceiling { get; set; } = 4;
    public bool Sky { get; set; }
    public int Light { get; set; } = 192;
    public int WallMaterial { get; set; }
    public int FloorMaterial { get; set; } = 1;
    public int CeilingMaterial { get; set; } = 2;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WallTexture { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FloorTexture { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CeilingTexture { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float FloorOffsetX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float FloorOffsetY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float CeilingOffsetX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float CeilingOffsetY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<WallFace>? WallFaces { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LiftSettings? Lift { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DoorSettings? Door { get; set; }
    [JsonIgnore] public IEnumerable<Edge> Edges =>
        Loop.Select((a,i) => new Edge(a, Loop[(i+1)%Loop.Count]));
}

public sealed class WallFace
{
    public int A { get; set; }
    public int B { get; set; }
    public int Material { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float OffsetX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float OffsetY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Upper { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Middle { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Lower { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Anchor { get; set; } = -1;
    [JsonIgnore] public Edge Edge => new(A,B);
    public WallFace Clone() => new()
    {
        A = A, B = B, Material = Material, OffsetX = OffsetX, OffsetY = OffsetY,
        Upper = Upper, Middle = Middle, Lower = Lower, Anchor = Anchor
    };
}

public sealed record LiftSettings(float Travel, float? ReturnDelay = null);

// Ceiling rises to OpenCeiling. Group keeps split pieces of one Doom door together.
public sealed record DoorSettings(float OpenCeiling, int Group = 0, bool StayOpen = false, bool Blazing = false);

public sealed record Window(int A, int B, float Sill, float Lintel)
{
    // Null follows nearby walls. Zero deliberately keeps the opening flat.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? Depth { get; init; }
    [JsonIgnore] public Edge Edge => new(A,B);
}

public sealed record Door(int A, int B)
{
    public float Depth { get; init; } = .5f;
    [JsonIgnore] public Edge Edge => new(A,B);

    public Vector2 HalfDepth(Level map)
    {
        var along = Vector2.Normalize(map.Vertices[B] - map.Vertices[A]);
        return new Vector2(-along.Y,along.X) * (Depth / 2);
    }
}

public sealed record Sprite
{
    public Vector2 Position { get; set; }
    public float Elevation { get; set; }
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public int Image { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Frame { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Family { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Angle { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Ambush { get; set; }
    [JsonIgnore]
    public bool Hidden { get; set; }
    // Projectiles keep their own height instead of sticking to the floor.
    [JsonIgnore]
    public bool Loose { get; set; }
    // Wall, floor, or ceiling normal for a rocket blast. Zero keeps a camera-facing sprite.
    [JsonIgnore]
    public Vector3 BlastNormal { get; set; }
    // Monster drops give less ammo than a weapon placed on the map.
    [JsonIgnore]
    public bool Dropped { get; set; }
}

public sealed class SpawnPoint
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Yaw { get; set; }
}

[JsonSourceGenerationOptions(IncludeFields = true, WriteIndented = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(Level))]
[JsonSerializable(typeof(SpawnPoint))]
internal partial class MapJson : JsonSerializerContext;

using System.Numerics;

namespace Doomrender;

public static class WorldChecks
{
    public static void Run()
    {
        static void Check(bool passed, string name)
        {
            if (!passed) throw new Exception(name);
            Console.WriteLine($"PASS  {name}");
        }

        var pcm = new byte[48];
        BitConverter.GetBytes((ushort)3).CopyTo(pcm, 0);
        BitConverter.GetBytes((ushort)11025).CopyTo(pcm, 2);
        BitConverter.GetBytes(40).CopyTo(pcm, 4);
        pcm[8 + 20] = 200;
        Check(DoomPcm.TryRead(pcm, out int rate, out var samples) && rate == 11025 &&
            samples.Length == 8 && samples[4] == 200, "Sound lump skips the pad samples");

        var corner = Corner();
        Geometry.Validate(corner);
        var portals = Hearing.Portals(corner);
        var heard = Hearing.Flood(corner, portals, 0, (_, _, _) => true);
        Check(heard[0] > 0 && heard[1] > 0 && heard[2] > 0, "Gunshot flood reaches around a corner");
        corner.SoundStops = [new Edge(3, 2), new Edge(6, 7)];
        Geometry.Validate(corner);
        var blocked = Hearing.Flood(corner, portals, 0, (_, _, _) => true);
        Check(blocked[0] > 0 && blocked[1] > 0 && blocked[2] == 0, "A second sound block stops the flood");
        Check(Hearing.Sight(corner, portals, 0, new Vector2(1, 1), new Vector2(1, 5), (_, _, _) => true) == false,
            "Sight does not cut through the corner wall");

        corner.SoundStops = null;
        var fight = new Encounter(corner, new WalkSpace(corner));
        var origin = new Vector2(1, 1);
        fight.Update(0.2f, origin, 0, 0, true, false);
        Check(fight.MoodOf(0) == "Chase", "Gunshot wakes a listening demon");
        Check(fight.MoodOf(1) == "Look", "Ambush imp ignores the gunshot");
        var hall = new Level
        {
            Vertices = [new(0, 0), new(10, 0), new(10, 4), new(0, 4)],
            Sectors = [new() { Loop = [0, 1, 2, 3], Ceiling = 4 }],
            Sprites = [new() { Position = new(8, 2), Family = "SARG", Frame = "SARGA1" }]
        };
        Geometry.Validate(hall);
        var chase = new Encounter(hall, new WalkSpace(hall));
        var player = new Vector2(1, 2);
        chase.Update(0.1f, player, 0, 0, true, false);
        var before = hall.Sprites[0].Position;
        for (int i = 0; i < 4; i++) chase.Update(0.1f, player, 0, 0, false, false);
        Check(Vector2.Distance(hall.Sprites[0].Position, player) < Vector2.Distance(before, player) - 0.2f,
            "Woken demon walks toward the player");

        var pit = new Level
        {
            Vertices = [new(0, 0), new(8, 0), new(8, 8), new(0, 8)],
            Sectors = [new() { Loop = [0, 1, 2, 3], Ceiling = 4 }],
            Sprites = [new() { Position = new(6, 1), Family = "TROO", Frame = "TROOA1" }],
            Spawn = new() { X = 1, Y = 1 }
        };
        Geometry.Validate(pit);
        var space = new WalkSpace(pit);
        Check(space.Start(out var spawn, out _, out _), "Pit has a start");
        var execution = new Encounter(pit, space);
        execution.HurtSprite(0, 15);
        Check(execution.HealthOf(0) == 45 && execution.MoodOf(0) is "Pain" or "Chase", "A pistol hit hurts and can stagger");
        execution.HurtSprite(0, 200);
        Check(execution.MoodOf(0) == "Death" && execution.HealthOf(0) < -60 && pit.Sprites[0].Frame == "TROON",
            "Damage past negative spawn health gibs the imp");

        string wadPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Assets", "DOOM2.WAD"));
        if (!File.Exists(wadPath))
        {
            Console.WriteLine("SKIP  DOOM2.WAD is not beside the tests");
            return;
        }
        var wadBytes = File.ReadAllBytes(wadPath);
        var wad = WadFile.Read(wadBytes);
        var pistol = wad.Lumps.First(l => l.Name == "DSPISTOL");
        Check(DoomPcm.TryRead(wadBytes.AsSpan(pistol.Position, pistol.Size), out rate, out samples) &&
            rate == 11025 && samples.Length > 1000 && samples.Any(s => s != samples[0]),
            "Pistol lump decodes to PCM");
        var songLump = wad.Lumps.First(l => l.Name == "D_RUNNIN");
        var song = DoomSong.Read(wadBytes.AsSpan(songLump.Position, songLump.Size));
        Check(song.Count(e => e.Kind == SongKind.NoteOn) > 20 && song[^1].Kind == SongKind.End && song[^1].Time > 20,
            "MAP01 music parses to a timed score");
        var map = DoomMap.Convert(wadBytes, "MAP01");
        Check(map.Map.Music == "D_RUNNIN", "MAP01 selects its music lump");
        Check(map.Map.SoundStops is { Count: > 0 }, "MAP01 keeps sound-block lines");
        int imps = map.Map.Sprites.Count(s => s.Family == "TROO");
        int ambush = map.Map.Sprites.Count(s => s.Ambush);
        Check(imps > 0, "MAP01 still places imps");
        Console.WriteLine($"PASS  MAP01 has {imps} imps and {ambush} ambush things");
    }

    private static Level Corner() => new()
    {
        Vertices =
        [
            new(0, 0), new(6, 0), new(6, 2), new(4, 2), new(0, 2),
            new(6, 6), new(4, 6), new(4, 4), new(0, 4), new(0, 6)
        ],
        Sectors =
        [
            new() { Loop = [0, 1, 2, 3, 4], Ceiling = 4 },
            new() { Loop = [3, 2, 5, 6, 7], Ceiling = 4 },
            new() { Loop = [8, 7, 6, 9], Ceiling = 4 }
        ],
        Sprites =
        [
            new() { Position = new(5, 3), Family = "SARG", Frame = "SARGA1" },
            new() { Position = new(2, 5), Family = "TROO", Frame = "TROOA1", Ambush = true }
        ],
        Spawn = new() { X = 1, Y = 1 }
    };
}

using System.Numerics;

namespace Doomrender;

public static class MovementChecks
{
    public static void Run()
    {
        static void Check(bool passed, string name)
        {
            if (!passed) throw new Exception(name);
            Console.WriteLine($"PASS  {name}");
        }

        static Level Rooms(float floor = 0, float ceiling = 4) => new()
        {
            Vertices = [new(0,0), new(4,0), new(4,4), new(0,4), new(8,0), new(8,4)],
            Sectors = [new() { Loop = [0,1,2,3] }, new() { Loop = [1,4,5,2], Floor = floor, Ceiling = ceiling }]
        };

        var player = new Player();
        Vector3 Eye() => player.Camera.Position;
        void Start(Level map)
        {
            Geometry.Validate(map);
            if (!player.Spawn(map)) throw new Exception("Expected a playable room");
        }
        void Move(int frames, bool run = false, float strafe = 0)
        {
            for (int i = 0; i < frames; i++)
                player.Advance(1f / 60, new(1, strafe), run);
        }

        Check(!player.Spawn(new Level()), "Empty map has no spawn");
        var low = Rooms();
        low.Sectors[0].Ceiling = 1;
        Start(low);
        Check(Eye().X == 6, "Skip rooms without standing clearance");
        low.Sectors[1].Ceiling = 1;
        Check(!player.Spawn(low), "Reject map without standing clearance");

        Start(Rooms());
        Move(1);
        Check(Eye().X is > 2 and < 2.05f, "Walk accelerates from rest");
        Move(17);
        float walk = Eye().X;
        for (int i = 0; i < 4; i++) player.Advance(.25f, default);
        var stopped = Eye();
        player.Advance(.25f, default);
        Check(walk > 3.85f && stopped.X - walk is > 0 and < .55f && stopped == Eye(),
            "Cover 1.85 units in 300 ms and brake within half a step");
        Start(Rooms());
        Move(18);
        for (int i = 0; i < 6; i++) player.Advance(1f/60, -Vector2.UnitX);
        Check(Eye().X < walk, "Reverse past the starting point within 100 ms");
        Start(Rooms());
        for (int i = 0; i < 9; i++) player.Advance(1f/30, Vector2.UnitX);
        Check(Math.Abs(Eye().X - walk) < .01f, "Same acceleration at 30 and 60 FPS");
        Start(Rooms());
        Move(12,strafe:1);
        Check(Eye().X > 3 && Math.Abs(Eye().Z - 2 - .96f * (Eye().X - 2)) < .01f,
            "Independent walking strafe thrust");
        Start(Rooms());
        Move(18, true);
        Check(Eye().X - 2 > (walk - 2) * 1.8f, "Shift increases speed");
        Start(Rooms());
        player.Advance(.25f, Vector2.UnitY, look: new(0, -3));
        Check(Eye().Z > 2 && Eye().X == 2 && Eye().Y == 1.6f, "Strafe stays horizontal at steep pitch");

        foreach (float rise in new[] { .5f, -.5f })
        {
            var stairs = Rooms(rise);
            stairs.Vertices.AddRange([new(5,0), new(5,4)]);
            stairs.Sectors[1].Loop = [1,6,7,2];
            stairs.Sectors.Add(new() { Loop = [6,4,5,7], Floor = 2 * rise, Ceiling = 4 });
            Start(stairs);
            float largest = 0;
            for (int i = 0; i < 50; i++)
            {
                float before = Eye().Y;
                Move(1);
                float change = (Eye().Y - before) * Math.Sign(rise);
                if (change < -.0001f) throw new Exception("Stair view bounced");
                largest = Math.Max(largest, change);
            }
            Check(largest is > 0 and < .14f && Math.Abs(Eye().Y - (1.6f + 2 * rise)) < .001f,
                $"Smooth consecutive {rise} steps without a camera snap");
        }
        Start(Rooms(.5f));
        Move(50);
        Check(Eye().X > 4 && Eye().Y == 2.1f, "Walk up a half-unit step");
        Move(120, true);
        Check(Eye().X is > 7.68f and < 7.71f, "Outer wall stops a running player");
        Start(Rooms(-1));
        Move(26);
        Check(Eye().X > 4.3f && Eye().Y is > .61f and < 1.6f, "Fall after clearing a ledge");
        Move(30);
        Check(Math.Abs(Eye().Y - .6f) < .001f, "Land on lower floor");
        Start(Rooms(1));
        Move(60, true);
        Check(Eye().X is > 3.68f and < 3.71f, "Tall step blocks running");
        Start(Rooms(.5f, 2));
        Move(60);
        Check(Eye().X < 4, "Destination headroom blocks step");
        var tight = Rooms(.5f);
        tight.Sectors[0].Ceiling = 2;
        Start(tight);
        Move(60);
        Check(Eye().X < 4, "Source headroom blocks step");

        void Ride(int frames, bool activate = true)
        {
            for (int i = 0; i < frames; i++)
                player.Advance(1f/60,default,use:activate && i == 0);
        }

        var elevator = Rooms(2);
        elevator.Sectors[0].Lift = new LiftSettings(2);
        Start(elevator);
        Ride(24);
        Check(Math.Abs(Eye().Y - 2.6f) < .001f && elevator.Sectors[0].Floor == 0,
            "Lift carries stationary player without changing editor geometry");
        Ride(180,false);
        Check(Eye().Y == 3.6f, "Manual lift waits at destination");
        Ride(60);
        Check(Eye().Y == 1.6f, "Space sends manual lift home");
        Ride(60);
        Move(30);
        Check(Eye().X > 5 && Eye().Y == 3.6f, "Step off raised lift onto landing");

        var lowering = Rooms(-1);
        lowering.Sectors[0].Lift = new LiftSettings(-1,1);
        var roundTrip = Level.Parse(lowering.Copy().Json());
        Check(roundTrip.Sectors[0].Lift == lowering.Sectors[0].Lift, "Lift settings survive save and reload");
        Start(roundTrip);
        Ride(78);
        Check(Math.Abs(Eye().Y - .6f) < .001f, "Lift return delay starts on arrival, not activation");
        Ride(42,false);
        Check(Eye().Y == 1.6f, "Timed lift returns with passenger");
        Ride(30);
        Move(24);
        Ride(100,false);
        Check(Eye().X > 4.5f && Eye().Y < .61f && player.PlayMap!.Sectors[0].Floor == 0,
            "Empty lift returns without moving a player who stepped off");
        Start(roundTrip);
        Check(Eye().Y == 1.6f, "Respawn resets lift motion");

        var lockRoom = Rooms();
        lockRoom.Sectors[0].Lift = new LiftSettings(-2);
        lockRoom.Doors.Add(new Door(1,2));
        Start(lockRoom);
        Move(24);
        Ride(24);
        Check(player.Doors![new Edge(1,2)].Open == 1 && Eye().Y == 1.6f,
            "Facing a nearby door operates it without activating the lift");

        var doorway = Rooms();
        doorway.Doors.Add(new Door(1,2) { Depth = 1 });
        var saved = Level.Parse(doorway.Copy().Json());
        Start(saved);
        var motion = player.Doors![new Edge(1,2)];
        Check(saved.Doors.Single().Depth == 1 && motion.Open == 0, "Door depth persists, motion starts closed");
        player.Advance(.1f,default,use:true);
        Check(motion.Open == 0, "Space cannot open a distant door");
        Move(12, true);
        Check(motion.Open == 0, "Walking into a door does not activate it");
        player.Advance(.1f,default,look:new(MathF.PI,0),use:true);
        Check(motion.Open == 0, "Space ignores a door behind the player");
        player.Advance(.125f,default,look:new(-MathF.PI,0),use:true);
        Check(motion.Open is > 0 and < 1 && Eye().X is > 3.19f and < 3.21f,
            "Opening panels block a runner at the front face");
        Move(24, true);
        Check(motion.Open == 1 && Eye().X > 4.5f, "Pass through the fully retracted door");
        for (int i = 0; i < 180; i++) motion.Advance(new(4,2),1f/60);
        Check(motion.Open == 1, "Door remains open inside the threshold");
        for (int i = 0; i < 120; i++) motion.Advance(new(12,2),1f/60);
        Check(motion.Open == 0, "Door closes after departure");
        DoorMotion.Use(player.Doors.Values,new(5,2),-Vector2.UnitX);
        motion.Advance(new(5,2),.125f);
        Check(motion.Open == .5f, "Door responds from either side");

        var window = Rooms();
        window.Windows.Add(new Window(1, 2, 0, 4));
        Start(window);
        Move(60, true, 1);
        Check(Eye().X is > 3.68f and < 3.71f && Eye().Z > 3.68f, "Full-height window remains solid");
        window.Windows[0] = new Window(1,2,1,3) { Depth = -.75f };
        Start(Level.Parse(window.Json()));
        Move(30, true);
        Check(Eye().X is > 2.94f and < 2.96f, "Negative window depth moves collision into the first room");
        window.Sectors[1].Loop.Reverse();
        window.Windows[0] = new Window(2,1,1,3) { Depth = .5f };
        Check(WindowFrame.Resolve(window,window.Windows[0]).Offset == new Vector2(.5f,0),
            "Positive depth follows second room despite reversed edge and winding");
        window.Windows[0] = window.Windows[0] with { Depth = 0 };
        Check(Level.Parse(window.Json()).Windows[0].Depth == 0, "Explicit flat window survives save");
        window.Windows[0] = window.Windows[0] with { Depth = null };
        Check(WindowFrame.Resolve(window,window.Windows[0]).Depth == .25f, "Default window has depth");
        window.Vertices[4] = new(4.875f,0);
        window.Vertices[5] = new(4.875f,4);
        window.Vertices = window.Vertices.Select(p => new Vector2(-p.Y, p.X)).ToList();
        Check(WindowFrame.Resolve(window,window.Windows[0]).Offset == new Vector2(0,.875f),
            "Automatic depth aligns with a narrow exterior wall");
        Start(window);
        Check(player.Camera.Target.Z > Eye().Z + .99f, "Face first window");

        Start(new Level
        {
            Vertices = [new(0,0), new(6,0), new(2,4), new(0,4)],
            Sectors = [new() { Loop = [0,1,2,3] }]
        });
        Move(40);
        Check(Eye().X > 3.7f && Eye().Z < 1.9f && Eye().X + Eye().Z < 5.59f,
            "Slide along a diagonal wall with radius clearance");
    }
}

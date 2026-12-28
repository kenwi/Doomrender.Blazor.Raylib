using System.Numerics;

namespace Doomrender;

internal sealed class Encounter
{
    private enum Mood { Look, Chase, Attack, Pain, Death }

    private sealed class Body
    {
        public int Index;
        public ActorStats Stats;
        public int Area;
        public int Health;
        public Mood Mood;
        public DoomCycle Cycle;
        public int Step;
        public float Tics;
        public bool Solid = true;
        public bool Woke;
        public bool Fired;
        public float Pause;
        public float Chatter;
        public bool HasCycle;
    }

    private sealed class Bolt
    {
        public int Index;
        public Vector2 Velocity;
        public int Damage;
        public float Life = 2.5f;
        public bool Player;
        public string Boom = "FIRXPL";
    }

    private readonly Level map;
    private readonly WalkSpace space;
    private readonly Dictionary<Edge, (int A, int B)> portals;
    private readonly List<Body> bodies = [];
    private readonly List<Bolt> bolts = [];
    private readonly List<(Vector2 Point, float Radius)> blockers = [];
    private int[] heard = [];
    private int heardFrom = -1;
    private float weaponWait;
    private Vector2 ear;
    private float earYaw;
    private static WadFile? pictures;

    public int Health { get; private set; } = 100;
    public bool Dead => Health <= 0;
    public int Awake => bodies.Count(b => b.Woke && b.Mood != Mood.Death);
    public int Alive => bodies.Count(b => b.Mood != Mood.Death);

    public Encounter(Level map, WalkSpace space)
    {
        this.map = map;
        this.space = space;
        portals = Hearing.Portals(map);
        for (int i = 0; i < map.Sprites.Count; i++)
        {
            var sprite = map.Sprites[i];
            if (!DoomActors.TryGet(sprite.Family, out var stats)) continue;
            int area = space.Find(sprite.Position);
            bodies.Add(new Body
            {
                Index = i,
                Stats = stats,
                Area = area,
                Health = stats.Health
            });
            Begin(bodies[^1], "Stand");
        }
    }

    public void Start()
    {
        Speaker.Engage();
        Speaker.StartMusic(map.Music);
    }

    public void Update(float dt, Vector2 player, float yaw, float feet, bool fire, bool rocket)
    {
        ear = player;
        earYaw = yaw;
        weaponWait = Math.Max(0, weaponWait - dt);
        if (fire) Shoot(player, yaw, false);
        if (rocket) Shoot(player, yaw, true);
        if (dt <= 0) return;
        foreach (var body in bodies)
        {
            if (body.Mood == Mood.Death) continue;
            var sprite = map.Sprites[body.Index];
            if (body.Area < 0) body.Area = space.Find(sprite.Position);
            bool sees = Sees(body, player);
            if (body.Mood == Mood.Look &&
                (sees || body.Area >= 0 && !sprite.Ambush && heard.Length == map.Sectors.Count && heard[body.Area] > 0))
                Wake(body);
            if (body.Mood == Mood.Chase)
                Chase(body, player, dt, sees);
            else if (body.Mood is Mood.Attack or Mood.Pain or Mood.Look)
                Animate(body, dt);
            if (body.Mood == Mood.Attack && body.Step >= 1 && !body.Fired)
                Strike(body, player, sees);
        }
        for (int i = bolts.Count - 1; i >= 0; i--)
            if (!Fly(bolts[i], dt, player, feet)) bolts.RemoveAt(i);
        foreach (var body in bodies)
            if (body.Mood == Mood.Death) Animate(body, dt);
        Stick();
    }

    public void Obstruct()
    {
        blockers.Clear();
        foreach (var body in bodies)
            if (body.Solid) blockers.Add((map.Sprites[body.Index].Position, body.Stats.WorldRadius));
        space.Blockers(blockers);
    }

    public void Repel(ref Vector2 player, float radius)
    {
        foreach (var body in bodies)
        {
            if (!body.Solid) continue;
            var sprite = map.Sprites[body.Index];
            var gap = player - sprite.Position;
            float need = radius + body.Stats.WorldRadius;
            if (gap.LengthSquared() >= need * need || gap.LengthSquared() < 0.0001f) continue;
            player = sprite.Position + Vector2.Normalize(gap) * (need + 0.01f);
        }
    }

    public string MoodOf(int sprite)
    {
        var body = bodies.Find(b => b.Index == sprite);
        return body == null ? "" : body.Mood.ToString();
    }

    public int HealthOf(int sprite)
    {
        var body = bodies.Find(b => b.Index == sprite);
        return body?.Health ?? 0;
    }

    public void HurtSprite(int sprite, int amount)
    {
        var body = bodies.Find(b => b.Index == sprite);
        if (body != null) Hurt(body, amount);
    }

    private void Shoot(Vector2 player, float yaw, bool rocket)
    {
        if (Dead || weaponWait > 0) return;
        weaponWait = rocket ? 0.9f : 0.4f;
        Speaker.Play(rocket ? "RLAUNC" : "PISTOL", player, player, yaw);
        Noise(space.Room);
        if (!rocket)
        {
            Hitscan(player, yaw, 5 + Random.Shared.Next(11));
            return;
        }
        var dir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
        if (!Launch(player + dir * 0.4f, dir, 20, 80 + Random.Shared.Next(80), "MISL", "BAREXP", true))
            Hitscan(player, yaw, 80 + Random.Shared.Next(80));
    }

    private void Hitscan(Vector2 from, float yaw, int damage)
    {
        var dir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
        Body? hit = null;
        float nearest = 80f;
        foreach (var body in bodies)
        {
            if (body.Mood == Mood.Death) continue;
            var sprite = map.Sprites[body.Index];
            var delta = sprite.Position - from;
            float along = Vector2.Dot(delta, dir);
            if (along <= 0) continue;
            float side = MathF.Abs(delta.X * dir.Y - delta.Y * dir.X);
            if (side > body.Stats.WorldRadius + 0.2f || along >= nearest) continue;
            if (!Sees(body, from)) continue;
            nearest = along;
            hit = body;
        }
        if (hit != null) Hurt(hit, damage);
    }

    private void Noise(int sector)
    {
        heardFrom = sector;
        heard = Hearing.Flood(map, portals, sector, space.OpenBetween);
    }

    private void Wake(Body body)
    {
        if (body.Woke || body.Mood == Mood.Death) return;
        body.Woke = true;
        body.Mood = Mood.Chase;
        body.Chatter = 1f;
        Begin(body, "Walk");
        Speaker.Play(body.Stats.See, map.Sprites[body.Index].Position, ear, earYaw);
    }

    private void Chase(Body body, Vector2 player, float dt, bool sees)
    {
        var sprite = map.Sprites[body.Index];
        var aim = player - sprite.Position;
        float dist = aim.Length();
        body.Pause = Math.Max(0, body.Pause - dt);
        if (dist > 0.001f)
        {
            var dir = aim / dist;
            sprite.Angle = MathF.Atan2(dir.Y, dir.X);
            if (sees && body.Stats.Melee && dist <= body.Stats.MeleeReach)
            {
                body.Mood = Mood.Attack;
                Begin(body, "Attack");
                return;
            }
            if (sees && body.Stats.Ranged != Ranged.None && body.Pause <= 0 && dist < 36f)
            {
                body.Mood = Mood.Attack;
                Begin(body, "Attack");
                return;
            }
            var step = dir * (body.Stats.WorldSpeed * dt);
            blockers.Clear();
            blockers.Add((player, WalkSpace.Radius));
            foreach (var other in bodies)
                if (other != body && other.Solid)
                    blockers.Add((map.Sprites[other.Index].Position, other.Stats.WorldRadius));
            space.Blockers(blockers);
            var position = sprite.Position;
            var elevation = sprite.Elevation;
            if (!space.Steer(ref position, ref elevation, ref body.Area, step, body.Stats.WorldRadius, body.Stats.WorldHeight))
            {
                var side = new Vector2(-dir.Y, dir.X) * (body.Stats.WorldSpeed * dt);
                if (!space.Steer(ref position, ref elevation, ref body.Area, side, body.Stats.WorldRadius, body.Stats.WorldHeight))
                    space.Steer(ref position, ref elevation, ref body.Area, -side, body.Stats.WorldRadius, body.Stats.WorldHeight);
            }
            sprite.Position = position;
            sprite.Elevation = elevation;
        }
        body.Chatter -= dt;
        if (body.Chatter <= 0)
        {
            body.Chatter = 2.5f + Random.Shared.NextSingle() * 2f;
            if (Random.Shared.Next(3) == 0)
                Speaker.Play(body.Stats.Active, sprite.Position, ear, earYaw);
        }
        Animate(body, dt);
    }

    private void Strike(Body body, Vector2 player, bool sees)
    {
        body.Fired = true;
        body.Pause = 0.8f;
        var sprite = map.Sprites[body.Index];
        Speaker.Play(body.Stats.AttackSound, sprite.Position, ear, earYaw);
        var aim = player - sprite.Position;
        float dist = aim.Length();
        if (body.Stats.Melee && dist <= body.Stats.MeleeReach)
        {
            HurtPlayer(body.Stats.Radius >= 30 ? 4 + Random.Shared.Next(8) * 4 : 3 + Random.Shared.Next(8) * 3);
            return;
        }
        if (!sees || dist < 0.001f) return;
        var dir = aim / dist;
        if (body.Stats.Ranged == Ranged.Hitscan)
        {
            HurtPlayer(3 + Random.Shared.Next(5) * 3);
            return;
        }
        if (body.Stats.Ranged == Ranged.Ball && body.Stats.Shot != null)
        {
            int speed = body.Stats.ShotSpeed <= 0 ? 10 : body.Stats.ShotSpeed;
            if (!Launch(sprite.Position + dir * (body.Stats.WorldRadius + 0.3f), dir, speed,
                    3 + Random.Shared.Next(8) * 3, body.Stats.Shot, "FIRXPL", false))
                HurtPlayer(3 + Random.Shared.Next(8) * 3);
        }
    }

    private bool Launch(Vector2 from, Vector2 dir, int speed, int damage, string family, string boom, bool player)
    {
        EnsurePictures();
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, family);
        if (frame == null) return false;
        int area = space.Find(from);
        float feet = area >= 0 ? map.Sectors[area].Floor + 0.8f : 0.8f;
        map.Sprites.Add(new Sprite
        {
            Position = from,
            Elevation = feet,
            Frame = frame,
            Family = family,
            Angle = MathF.Atan2(dir.Y, dir.X),
            Loose = true
        });
        bolts.Add(new Bolt
        {
            Index = map.Sprites.Count - 1,
            Velocity = dir * (speed * 35f * DoomMap.Scale),
            Damage = damage,
            Player = player,
            Boom = boom
        });
        return true;
    }

    private bool Fly(Bolt bolt, float dt, Vector2 player, float feet)
    {
        var sprite = map.Sprites[bolt.Index];
        bolt.Life -= dt;
        if (bolt.Life <= 0)
        {
            Boom(bolt, sprite.Position);
            return false;
        }
        var delta = bolt.Velocity * dt;
        int area = space.Find(sprite.Position);
        float floor = area >= 0 ? map.Sectors[area].Floor : sprite.Elevation;
        var position = sprite.Position;
        space.Blockers([]);
        if (area < 0 || !space.Steer(ref position, ref floor, ref area, delta, 0.2f, 0.4f))
        {
            Boom(bolt, sprite.Position);
            return false;
        }
        sprite.Position = position;
        sprite.Elevation = floor + 0.8f;
        if (bolt.Player)
        {
            foreach (var body in bodies)
            {
                if (body.Mood == Mood.Death) continue;
                var target = map.Sprites[body.Index];
                if (Vector2.DistanceSquared(target.Position, sprite.Position) >
                    (body.Stats.WorldRadius + 0.3f) * (body.Stats.WorldRadius + 0.3f)) continue;
                Hurt(body, bolt.Damage);
                Boom(bolt, sprite.Position);
                return false;
            }
        }
        else if (Vector2.DistanceSquared(player, sprite.Position) < 0.45f * 0.45f &&
                 MathF.Abs(feet - sprite.Elevation) < 1.2f)
        {
            HurtPlayer(bolt.Damage);
            Boom(bolt, sprite.Position);
            return false;
        }
        return true;
    }

    private void Boom(Bolt bolt, Vector2 at)
    {
        map.Sprites[bolt.Index].Hidden = true;
        Speaker.Play(bolt.Boom, at, ear, earYaw);
    }

    private void Hurt(Body body, int amount)
    {
        if (body.Mood == Mood.Death || amount <= 0) return;
        body.Health -= amount;
        var sprite = map.Sprites[body.Index];
        if (body.Health <= 0)
        {
            bool gib = body.Health < -body.Stats.Health;
            Speaker.Play(gib ? "SLOP" : body.Stats.Death, sprite.Position, ear, earYaw);
            body.Mood = Mood.Death;
            body.Woke = true;
            Begin(body, gib ? "Gib" : "Death");
            if (!body.HasCycle) body.Solid = false;
            return;
        }
        if (Random.Shared.Next(256) < body.Stats.Pain)
        {
            Speaker.Play(body.Stats.PainSound, sprite.Position, ear, earYaw);
            body.Mood = Mood.Pain;
            Begin(body, "Pain");
            return;
        }
        if (body.Mood == Mood.Look) Wake(body);
    }

    private void HurtPlayer(int amount)
    {
        if (Dead || amount <= 0) return;
        Health = Math.Max(0, Health - amount);
        Speaker.Play(Health == 0 ? "PLDETH" : "PLPAIN", ear, ear, earYaw);
    }

    private bool Sees(Body body, Vector2 target) =>
        body.Area >= 0 && Hearing.Sight(map, portals, body.Area, map.Sprites[body.Index].Position, target, space.OpenBetween);

    private void Animate(Body body, float dt)
    {
        if (!body.HasCycle) return;
        var tick = Advance(body, dt);
        if (body.Mood == Mood.Death && body.Step >= Math.Max(1, body.Cycle.Steps.Length / 2))
            body.Solid = false;
        if (tick != Tick.Done) return;
        if (body.Mood is Mood.Attack or Mood.Pain)
        {
            body.Mood = Mood.Chase;
            Begin(body, "Walk");
        }
    }

    private enum Tick { Wait, Next, Done }

    private Tick Advance(Body body, float dt)
    {
        if (!body.HasCycle || body.Cycle.Steps.Length == 0) return Tick.Wait;
        int duration = body.Cycle.Steps[body.Step].Tics;
        if (duration < 0) return Tick.Wait;
        body.Tics += dt * 35f;
        if (body.Tics < duration) return Tick.Wait;
        body.Tics -= duration;
        if (body.Step + 1 < body.Cycle.Steps.Length)
        {
            body.Step++;
            Show(body);
            return Tick.Next;
        }
        if (body.Cycle.Loop)
        {
            body.Step = 0;
            Show(body);
            return Tick.Next;
        }
        return Tick.Done;
    }

    private void Begin(Body body, string name)
    {
        DoomCycle? cycle = null;
        foreach (var candidate in DoomCycles.For(map.Sprites[body.Index]))
            if (candidate.Name == name) cycle = candidate;
        if (cycle == null && name is "Walk" or "Attack" or "Gib")
        {
            string fallback = name == "Gib" ? "Death" : "Stand";
            foreach (var candidate in DoomCycles.For(map.Sprites[body.Index]))
                if (candidate.Name == fallback) cycle = candidate;
        }
        if (cycle == null)
        {
            body.HasCycle = false;
            return;
        }
        body.Cycle = cycle.Value;
        body.HasCycle = true;
        body.Step = 0;
        body.Tics = 0;
        body.Fired = false;
        Show(body);
    }

    private void Show(Body body)
    {
        if (!body.HasCycle || body.Cycle.Steps.Length == 0) return;
        map.Sprites[body.Index].Frame = body.Cycle.Steps[body.Step].Frame;
    }

    private void Stick()
    {
        foreach (var sprite in map.Sprites)
        {
            if (sprite.Hidden || sprite.Loose) continue;
            int area = space.Find(sprite.Position);
            if (area >= 0) sprite.Elevation = map.Sectors[area].Floor;
        }
    }

    private static void EnsurePictures()
    {
        if (pictures != null || !File.Exists("assets/DOOM2.WAD")) return;
        pictures = WadFile.Read(File.ReadAllBytes("assets/DOOM2.WAD"));
    }
}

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
        public int Reaction = 8;
        public int MoveCount;
        public int Dir = -1;
        public bool JustAttacked;
        public bool JustHit;
        public bool Blocked;
        public float Think;
        public bool Dropped;
        public int Target = -1;
        public int Threshold;
    }

    private sealed class Bolt
    {
        public int Index;
        public Vector2 Velocity;
        public int Damage;
        public float Life = 2.5f;
        public bool Player;
        public int Owner = -1;
        public string Boom = "FIRXPL";
    }

    private sealed class Fade
    {
        public int Index;
        public float Life;
    }

    private readonly Level map;
    private readonly WalkSpace space;
    private readonly Dictionary<Edge, (int A, int B)> portals;
    private readonly List<Body> bodies = [];
    private readonly List<Bolt> bolts = [];
    private readonly List<Fade> fades = [];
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
            if (body.Mood == Mood.Look && Notices(body, sprite, sees))
                Wake(body, fromDamage: false);
            if (body.Mood == Mood.Chase)
                Chase(body, player, dt, sees);
            else if (body.Mood is Mood.Attack or Mood.Pain or Mood.Look)
                Animate(body, dt);
            if (body.Mood == Mood.Attack && !body.Fired &&
                body.Step >= DoomActors.AttackFrame(sprite.Family))
                Strike(body, player, sees);
        }
        for (int i = bolts.Count - 1; i >= 0; i--)
            if (!Fly(bolts[i], dt, player, feet)) bolts.RemoveAt(i);
        foreach (var body in bodies)
            if (body.Mood == Mood.Death) Animate(body, dt);
        for (int i = fades.Count - 1; i >= 0; i--)
        {
            fades[i].Life -= dt;
            if (fades[i].Life > 0) continue;
            map.Sprites[fades[i].Index].Hidden = true;
            fades.RemoveAt(i);
        }
        for (int i = 0; i < map.Sprites.Count; i++)
        {
            var item = map.Sprites[i];
            if (item.Hidden || item.Family != "CLIP") continue;
            if (Vector2.DistanceSquared(item.Position, player) > 0.45f * 0.45f) continue;
            item.Hidden = true;
            Speaker.Play("ITEMUP", item.Position, player, yaw);
        }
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

    private void Wake(Body body, bool fromDamage)
    {
        if (body.Woke || body.Mood == Mood.Death) return;
        body.Woke = true;
        body.Reaction = fromDamage ? 0 : 8;
        body.MoveCount = 0;
        body.Dir = -1;
        body.Mood = Mood.Chase;
        Begin(body, "Walk");
        var family = map.Sprites[body.Index].Family;
        string see = DoomActors.SeeSound(family);
        if (see.Length == 0) see = body.Stats.See;
        Speaker.Play(see, map.Sprites[body.Index].Position, ear, earYaw);
    }

    private static readonly Vector2[] Dirs =
    [
        new(1, 0),
        Vector2.Normalize(new(1, -1)),
        new(0, -1),
        Vector2.Normalize(new(-1, -1)),
        new(-1, 0),
        Vector2.Normalize(new(-1, 1)),
        new(0, 1),
        Vector2.Normalize(new(1, 1))
    ];

    private void Chase(Body body, Vector2 player, float dt, bool sees)
    {
        var family = map.Sprites[body.Index].Family;
        float period = DoomActors.ChaseTics(family) / 35f;
        float rate = body.Stats.Speed * DoomMap.Scale / period;
        if (body.Dir >= 0)
        {
            var sprite = map.Sprites[body.Index];
            sprite.Angle = MathF.Atan2(Dirs[body.Dir].Y, Dirs[body.Dir].X);
            var position = sprite.Position;
            var elevation = sprite.Elevation;
            FillBlockers(body, player);
            if (!space.Steer(ref position, ref elevation, ref body.Area, Dirs[body.Dir] * (rate * dt),
                    body.Stats.WorldRadius, body.Stats.WorldHeight, 24f * DoomMap.Scale))
                body.Blocked = true;
            else
            {
                sprite.Position = position;
                sprite.Elevation = elevation;
            }
        }
        body.Think += dt;
        while (body.Mood == Mood.Chase && body.Think >= period)
        {
            body.Think -= period;
            ChaseStep(body, player, sees);
        }
        if (body.Mood == Mood.Chase) Animate(body, dt);
    }

    private void ChaseStep(Body body, Vector2 player, bool sees)
    {
        if (body.Reaction > 0) body.Reaction--;
        if (body.Threshold > 0)
        {
            if (body.Target >= 0 && bodies.Exists(candidate => candidate.Index == body.Target && candidate.Mood != Mood.Death))
                body.Threshold--;
            else body.Threshold = 0;
        }
        if (body.JustAttacked)
        {
            body.JustAttacked = false;
            NewChaseDir(body, player);
            return;
        }
        var sprite = map.Sprites[body.Index];
        var aimPoint = TargetOf(body, player);
        bool seesTarget = body.Target < 0 ? sees : Sees(body, aimPoint);
        var aim = aimPoint - sprite.Position;
        float dist = aim.Length();
        float melee = (44f + TargetRadius(body)) * DoomMap.Scale;
        if (seesTarget && body.Stats.Melee && dist < melee)
        {
            BeginAttack(body, missile: false);
            return;
        }
        if (body.MoveCount == 0 && body.Stats.Ranged != Ranged.None && seesTarget)
        {
            if (body.JustHit || body.Reaction == 0 && WantsMissile(body, dist))
            {
                body.JustHit = false;
                BeginAttack(body, missile: true);
                return;
            }
            body.JustHit = false;
        }
        bool moved = body.Dir >= 0 && !body.Blocked;
        body.Blocked = false;
        if (--body.MoveCount < 0 || !moved)
            NewChaseDir(body, player);
        if (Random.Shared.Next(256) < 3)
            Speaker.Play(body.Stats.Active, sprite.Position, ear, earYaw);
    }

    private int TargetRadius(Body body)
    {
        if (body.Target < 0) return 16;
        var other = bodies.Find(candidate => candidate.Index == body.Target);
        return other?.Stats.Radius ?? 16;
    }

    private void BeginAttack(Body body, bool missile)
    {
        body.Mood = Mood.Attack;
        body.JustAttacked = missile;
        var aim = TargetOf(body, ear) - map.Sprites[body.Index].Position;
        if (aim.LengthSquared() > 0.0001f)
            map.Sprites[body.Index].Angle = MathF.Atan2(aim.Y, aim.X);
        Begin(body, "Attack");
    }

    private bool WantsMissile(Body body, float dist)
    {
        float mapDist = dist / DoomMap.Scale - 64f;
        if (!body.Stats.Melee) mapDist -= 128f;
        if (mapDist > 200f) mapDist = 200f;
        if (mapDist <= 0f) return true;
        return Random.Shared.Next(256) >= (int)mapDist;
    }

    private void NewChaseDir(Body body, Vector2 player)
    {
        var sprite = map.Sprites[body.Index];
        var aim = TargetOf(body, player) - sprite.Position;
        int east = aim.X > 10f * DoomMap.Scale ? 0 : aim.X < -10f * DoomMap.Scale ? 4 : -1;
        int north = aim.Y < -10f * DoomMap.Scale ? 2 : aim.Y > 10f * DoomMap.Scale ? 6 : -1;
        int turn = body.Dir < 0 ? -1 : (body.Dir + 4) & 7;
        int diagonal = east >= 0 && north >= 0 ? ((east == 0 ? 0 : 4) + (north == 2 ? 1 : -1) + 8) & 7 : -1;
        if (east == 0 && north == 2) diagonal = 1;
        else if (east == 0 && north == 6) diagonal = 7;
        else if (east == 4 && north == 2) diagonal = 3;
        else if (east == 4 && north == 6) diagonal = 5;
        if (TryDir(body, diagonal, turn)) return;
        if (Random.Shared.Next(256) > 200 || MathF.Abs(aim.Y) > MathF.Abs(aim.X))
            (east, north) = (north, east);
        if (TryDir(body, east, turn)) return;
        if (TryDir(body, north, turn)) return;
        if (TryDir(body, body.Dir, turn)) return;
        int start = Random.Shared.Next(2) == 0 ? 0 : 7;
        int step = start == 0 ? 1 : -1;
        for (int i = 0; i < 8; i++)
        {
            int dir = start + step * i;
            if (dir < 0) dir += 8;
            if (TryDir(body, dir, turn)) return;
        }
        if (!TryDir(body, turn, -2))
        {
            body.Dir = -1;
            OpenAhead(body, player);
        }
    }

    private bool TryDir(Body body, int dir, int avoid)
    {
        if (dir < 0 || dir == avoid) return false;
        var sprite = map.Sprites[body.Index];
        var position = sprite.Position;
        var elevation = sprite.Elevation;
        int area = body.Area;
        FillBlockers(body, ear);
        var step = Dirs[dir] * (body.Stats.Speed * DoomMap.Scale);
        if (!space.Steer(ref position, ref elevation, ref area, step, body.Stats.WorldRadius, body.Stats.WorldHeight,
                24f * DoomMap.Scale))
            return false;
        body.Dir = dir;
        body.MoveCount = Random.Shared.Next(16);
        body.Blocked = false;
        return true;
    }

    private void OpenAhead(Body body, Vector2 player)
    {
        var sprite = map.Sprites[body.Index];
        var forward = body.Dir >= 0 ? Dirs[body.Dir] : TargetOf(body, player) - sprite.Position;
        if (forward.LengthSquared() < 0.0001f) return;
        forward = Vector2.Normalize(forward);
        DoorMotion.Use(space.Doors.Values, sprite.Position, forward);
        space.UseCeilingDoor(sprite.Position, forward);
    }

    private void FillBlockers(Body body, Vector2 player)
    {
        blockers.Clear();
        blockers.Add((player, WalkSpace.Radius));
        foreach (var other in bodies)
            if (other != body && other.Solid)
                blockers.Add((map.Sprites[other.Index].Position, other.Stats.WorldRadius));
        space.Blockers(blockers);
    }

    private Vector2 TargetOf(Body body, Vector2 player)
    {
        if (body.Target >= 0)
        {
            var other = bodies.Find(candidate => candidate.Index == body.Target && candidate.Mood != Mood.Death);
            if (other == null) body.Target = -1;
            else return map.Sprites[other.Index].Position;
        }
        return player;
    }

    private bool Notices(Body body, Sprite sprite, bool sees)
    {
        var target = TargetOf(body, ear);
        float dist = Vector2.Distance(sprite.Position, target);
        bool noise = body.Area >= 0 && heard.Length == map.Sectors.Count && heard[body.Area] > 0;
        if (sprite.Ambush) return sees;
        if (noise) return true;
        if (!sees) return false;
        if (dist <= 64f * DoomMap.Scale) return true;
        var aim = target - sprite.Position;
        float facing = MathF.Atan2(aim.Y, aim.X) - sprite.Angle;
        facing = MathF.Abs(MathF.Atan2(MathF.Sin(facing), MathF.Cos(facing)));
        return facing <= MathF.PI / 2f;
    }

    private void Strike(Body body, Vector2 player, bool sees)
    {
        body.Fired = true;
        var sprite = map.Sprites[body.Index];
        var aimPoint = TargetOf(body, player);
        var aim = aimPoint - sprite.Position;
        float dist = aim.Length();
        if (dist < 0.001f) return;
        var dir = aim / dist;
        float melee = (44f + TargetRadius(body)) * DoomMap.Scale;
        bool inMelee = body.Stats.Melee && dist < melee;
        if (inMelee)
        {
            int damage = body.Stats.Radius >= 30
                ? (Random.Shared.Next(8) + 1) * 4
                : (Random.Shared.Next(8) + 1) * 3;
            Speaker.Play(sprite.Family == "TROO" ? "CLAW" : body.Stats.AttackSound, sprite.Position, ear, earYaw);
            if (body.Target < 0 && sees)
                HurtPlayer(damage);
            return;
        }
        if (sprite.Family == "POSS" || body.Stats.Ranged == Ranged.Hitscan)
        {
            Speaker.Play(sprite.Family == "POSS" ? "PISTOL" : body.Stats.AttackSound, sprite.Position, ear, earYaw);
            FirePellet(body, sprite, dir, (Random.Shared.Next(5) + 1) * 3);
            return;
        }
        if (body.Stats.Ranged == Ranged.Ball && body.Stats.Shot != null)
        {
            Speaker.Play(body.Stats.AttackSound, sprite.Position, ear, earYaw);
            int speed = body.Stats.ShotSpeed <= 0 ? 10 : body.Stats.ShotSpeed;
            Launch(sprite.Position + dir * (body.Stats.WorldRadius + 0.3f), dir, speed,
                (Random.Shared.Next(8) + 1) * 3, body.Stats.Shot, "FIRXPL", false, body.Index);
        }
    }

    private void FirePellet(Body body, Sprite sprite, Vector2 dir, int damage)
    {
        float spread = (Random.Shared.Next(256) - Random.Shared.Next(256)) * (MathF.PI / 2048f);
        float angle = MathF.Atan2(dir.Y, dir.X) + spread;
        var shot = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        float limit = 2048f * DoomMap.Scale;
        int hit = -1;
        float best = limit;
        foreach (var other in bodies)
        {
            if (other == body || other.Mood == Mood.Death) continue;
            var delta = map.Sprites[other.Index].Position - sprite.Position;
            float along = Vector2.Dot(delta, shot);
            float side = MathF.Abs(delta.X * shot.Y - delta.Y * shot.X);
            if (along <= 0 || along >= best || side >= other.Stats.WorldRadius) continue;
            if (!Hearing.Sight(map, portals, body.Area, sprite.Position, map.Sprites[other.Index].Position, space.OpenBetween))
                continue;
            best = along;
            hit = other.Index;
        }
        if (body.Target < 0)
        {
            var delta = ear - sprite.Position;
            float along = Vector2.Dot(delta, shot);
            float side = MathF.Abs(delta.X * shot.Y - delta.Y * shot.X);
            if (along > 0 && along < best && side < 16f * DoomMap.Scale &&
                Hearing.Sight(map, portals, body.Area, sprite.Position, ear, space.OpenBetween))
            {
                HurtPlayer(damage);
                Splash(sprite.Position + shot * along, damage, blood: true);
                return;
            }
        }
        if (hit >= 0)
        {
            var victim = bodies.Find(candidate => candidate.Index == hit);
            if (victim != null) Hurt(victim, damage, body.Index);
            Splash(sprite.Position + shot * best, damage, blood: true);
            return;
        }
        Splash(sprite.Position + shot * Math.Min(8f, best), 0, blood: false);
    }

    private void Splash(Vector2 point, int damage, bool blood)
    {
        EnsurePictures();
        string prefix = blood ? "BLUD" : "PUFF";
        char letter = !blood ? 'A' : damage <= 8 ? 'A' : damage <= 12 ? 'B' : 'C';
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, prefix);
        if (frame != null && frame.Length >= 5) frame = frame[..4] + letter + frame[5..];
        frame ??= prefix + letter + "0";
        int area = space.Find(point);
        map.Sprites.Add(new Sprite
        {
            Position = point,
            Elevation = area >= 0 ? map.Sectors[area].Floor : 0,
            Family = prefix,
            Frame = frame,
            Loose = true
        });
        fades.Add(new Fade { Index = map.Sprites.Count - 1, Life = 0.25f });
    }

    private bool Launch(Vector2 from, Vector2 dir, int speed, int damage, string family, string boom, bool player,
        int owner = -1)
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
            Owner = owner,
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
        if (sprite.Family == "BAL1" && sprite.Frame.Length >= 6)
            sprite.Frame = sprite.Frame[..4] + (((int)(bolt.Life * 17.5f) & 1) == 0 ? "A0" : "B0");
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
        Body? struck = null;
        float best = float.MaxValue;
        foreach (var body in bodies)
        {
            if (body.Index == bolt.Owner || body.Mood == Mood.Death) continue;
            float gap = Vector2.DistanceSquared(map.Sprites[body.Index].Position, sprite.Position);
            float need = body.Stats.WorldRadius + 6f * DoomMap.Scale;
            if (gap >= need * need || gap >= best) continue;
            best = gap;
            struck = body;
        }
        float playerNeed = 22f * DoomMap.Scale;
        float playerGap = Vector2.DistanceSquared(player, sprite.Position);
        bool hitPlayer = !bolt.Player && playerGap < playerNeed * playerNeed &&
                         MathF.Abs(feet - sprite.Elevation) < 1.2f && playerGap < best;
        if (hitPlayer)
        {
            HurtPlayer(bolt.Damage);
            Boom(bolt, sprite.Position);
            return false;
        }
        if (struck != null)
        {
            Hurt(struck, bolt.Damage, bolt.Owner);
            Boom(bolt, sprite.Position);
            return false;
        }
        return true;
    }

    private void Boom(Bolt bolt, Vector2 at)
    {
        var sprite = map.Sprites[bolt.Index];
        Speaker.Play(bolt.Boom, at, ear, earYaw);
        if (sprite.Family == "BAL1")
        {
            if (sprite.Frame.Length >= 6) sprite.Frame = sprite.Frame[..4] + "C0";
            fades.Add(new Fade { Index = bolt.Index, Life = 0.2f });
            return;
        }
        sprite.Hidden = true;
    }

    private void Hurt(Body body, int amount, int source = -1)
    {
        if (body.Mood == Mood.Death || amount <= 0) return;
        body.Health -= amount;
        body.Reaction = 0;
        var sprite = map.Sprites[body.Index];
        if (source >= 0)
        {
            var attacker = map.Sprites[source].Family;
            if (attacker is "VILE" or "PAIN") source = -2;
        }
        if (source != -2 && source != body.Index && body.Threshold == 0)
        {
            body.Target = source;
            body.Threshold = 100;
        }
        if (body.Health <= 0)
        {
            bool gib = body.Health < -body.Stats.Health;
            body.Mood = Mood.Death;
            body.Woke = true;
            Begin(body, gib ? "Gib" : "Death");
            if (!DoomActors.Classic(sprite.Family))
                Speaker.Play(gib ? "SLOP" : body.Stats.Death, sprite.Position, ear, earYaw);
            else if (sprite.Family == "POSS" && !body.Dropped)
            {
                body.Dropped = true;
                DropClip(sprite);
            }
            if (!body.HasCycle) body.Solid = false;
            return;
        }
        if (Random.Shared.Next(256) < body.Stats.Pain)
        {
            body.JustHit = true;
            body.Woke = true;
            Speaker.Play(body.Stats.PainSound, sprite.Position, ear, earYaw);
            body.Mood = Mood.Pain;
            Begin(body, "Pain");
            return;
        }
        if (body.Mood == Mood.Look) Wake(body, fromDamage: true);
    }

    private void DropClip(Sprite owner)
    {
        EnsurePictures();
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, "CLIP");
        map.Sprites.Add(new Sprite
        {
            Position = owner.Position,
            Elevation = owner.Elevation,
            Family = "CLIP",
            Frame = frame ?? "CLIPA0"
        });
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
        if (body.Mood == Mood.Death && !DoomActors.Classic(map.Sprites[body.Index].Family) &&
            body.Step >= Math.Max(1, body.Cycle.Steps.Length / 2))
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
        if (body.Mood != Mood.Death || !DoomActors.Classic(map.Sprites[body.Index].Family)) return;
        bool gib = body.Cycle.Name == "Gib";
        var family = map.Sprites[body.Index].Family;
        if (body.Step == 1)
            Speaker.Play(gib ? "SLOP" : DoomActors.DeathSound(family), map.Sprites[body.Index].Position, ear, earYaw);
        int fall = family == "TROO" ? 3 : 2;
        if (body.Step == fall) body.Solid = false;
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

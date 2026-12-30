using System.Numerics;

namespace Doomrender;

internal sealed partial class Encounter
{
    private enum Mood { Look, Chase, Attack, Pain, Death, Raise, Charge }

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
        public Vector2 Charge;
        public float Rise;
        public bool HasCycle;
        public int Reaction = 8;
        public int MoveCount;
        public int Dir = -1;
        public bool JustAttacked;
        public bool JustHit;
        public bool Blocked;
        public float Think;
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
        public float Rise;
        public int? Tracer;
        public float TurnWait;
        public int Area = -1;
    }

    private sealed class Blast
    {
        public int Index;
        public int Step;
        public float Wait;
        public string Family = "MISL";
        public char First = 'B';
        public int Last = 2;
        public bool Spray;
        public float Angle;
    }

    private sealed class Fade
    {
        public int Index;
        public float Life;
        public float Wait;
        public string Family = "";
        public char Letter;
        public char End;
        public int Dir = 1;
        public float Tics = 4;
    }

    private readonly Level map;
    private readonly WalkSpace space;
    private readonly Dictionary<Edge, (int A, int B)> portals;
    private readonly List<Body> bodies = [];
    private readonly List<Bolt> bolts = [];
    private readonly List<Fade> fades = [];
    private readonly List<Blast> blasts = [];
    private readonly List<(Vector2 Point, float Radius)> blockers = [];
    private int[] heard = [];
    private int heardFrom = -1;
    private readonly Arsenal arsenal = new();
    private Vector2 ear;
    private float aimPitch;
    private float aimEye = 1.6f;
    private float playerFloor;
    private float stepTime;
    private float earYaw;
    private Vector2 pull;
    private float? faceYaw;
    private static WadFile? pictures;
    private static int pictureGeneration = -1;

    public int Health { get; private set; } = 100;
    public bool Dead => Health <= 0;
    public int Awake => bodies.Count(b => b.Woke && b.Mood != Mood.Death);
    public int Alive => bodies.Count(b => b.Mood != Mood.Death);
    public int Ammo => arsenal.Ammo;
    public string WeaponFrame => arsenal.WeaponFrame;
    public string? FlashFrame => arsenal.FlashFrame;
    public float WeaponY => arsenal.OffsetY;
    internal Vector2 Ear => ear;
    internal float EarYaw => earYaw;
    internal Vector2 ConsumePull()
    {
        var value = pull;
        pull = default;
        return value;
    }
    internal float? ConsumeFace()
    {
        float? value = faceYaw;
        faceYaw = null;
        return value;
    }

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

    public void Update(float dt, Vector2 player, float yaw, float feet, bool fire, int weapon,
        float pitch = 0, float eye = 1.6f, bool allWeapons = false)
    {
        ear = player;
        playerFloor = feet;
        stepTime = Math.Max(dt, 0);
        earYaw = yaw;
        aimPitch = pitch;
        aimEye = eye;
#if DEBUG
        if (allWeapons && !Dead)
        {
            arsenal.GiveAll();
            Speaker.Play("WPNUP", player, player, yaw);
        }
#endif
        if (weapon > 0) arsenal.Select(weapon);
        arsenal.Advance(Math.Max(dt, 0), fire, Dead, this);
        if (dt <= 0) return;
        // Summoned souls join the simulation on the following update.
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            var body = bodies[i];
            if (body.Mood == Mood.Death) continue;
            var sprite = map.Sprites[body.Index];
            if (body.Area < 0) body.Area = space.Find(sprite.Position);
            bool sees = Sees(body, player);
            if (body.Mood == Mood.Look && Notices(body, sprite, sees))
                Wake(body, fromDamage: false);
            if (body.Mood == Mood.Chase)
                Chase(body, player, dt, sees);
            else if (body.Mood == Mood.Charge)
                Charge(body, dt);
            else
                Animate(body, dt);
        }
        for (int i = bolts.Count - 1; i >= 0; i--)
            if (!Fly(bolts[i], dt, player, feet)) bolts.RemoveAt(i);
        AdvanceBlasts(dt);
        for (int i = bodies.Count - 1; i >= 0; i--)
            if (bodies[i].Mood == Mood.Death) Animate(bodies[i], dt);
        for (int i = fades.Count - 1; i >= 0; i--)
        {
            var fade = fades[i];
            fade.Life -= dt;
            fade.Wait -= dt;
            if (fade.Wait <= 0 && fade.Letter != fade.End)
            {
                fade.Letter = (char)(fade.Letter + fade.Dir);
                fade.Wait += fade.Tics / 35f;
                map.Sprites[fade.Index].Frame = fade.Family + fade.Letter + "0";
            }
            if (fade.Life > 0) continue;
            map.Sprites[fade.Index].Hidden = true;
            fades.RemoveAt(i);
        }
        for (int i = 0; i < map.Sprites.Count; i++)
        {
            var item = map.Sprites[i];
            if (item.Hidden || item.Family == null) continue;
            if (Vector2.DistanceSquared(item.Position, player) > 0.45f * 0.45f) continue;
            if (DoomWeapons.Pickup(item.Family) is { } gun)
            {
                if (!arsenal.Give(gun, item.Dropped)) continue;
                item.Hidden = true;
                Speaker.Play("WPNUP", item.Position, player, yaw);
                continue;
            }
            if (DoomWeapons.AmmoPickup(item.Family) is not { } pack) continue;
            if (!arsenal.GiveAmmo(pack.Kind, pack.Clips)) continue;
            item.Hidden = true;
            Speaker.Play("ITEMUP", item.Position, player, yaw);
        }
        foreach (var body in bodies)
            if (body.Solid)
                foreach (var door in space.Doors.Values)
                    door.HoldNear(map.Sprites[body.Index].Position);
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

    public void Punch()
    {
        Speaker.Play("PUNCH", ear, ear, earYaw);
        Melee((Random.Shared.Next(10) + 1) * 2, 64f, puff: 'C', pullTarget: false);
    }

    public void Saw()
    {
        if (!Melee((Random.Shared.Next(10) + 1) * 2, 65f, puff: 'A', pullTarget: true))
            Speaker.Play("SAWFUL", ear, ear, earYaw);
        else
            Speaker.Play("SAWHIT", ear, ear, earYaw);
    }

    public void Bullets(int pellets, bool accurate)
    {
        Noise(space.Room);
        // Player hitscan spread is (P_Random()-P_Random())<<18, or pi/8192 per step.
        for (int i = 0; i < pellets; i++)
            PlayerShot(earYaw, (Random.Shared.Next(3) + 1) * 5, accurate ? 0 : MathF.PI / 8192f);
    }

    public void Shotgun()
    {
        Noise(space.Room);
        for (int i = 0; i < 7; i++)
            PlayerShot(earYaw, (Random.Shared.Next(3) + 1) * 5, MathF.PI / 8192f);
    }

    public void SuperShot()
    {
        Noise(space.Room);
        // Super shotgun spread is (P_Random()-P_Random())<<19, or pi/4096 per step.
        for (int i = 0; i < 20; i++)
            PlayerShot(earYaw, (Random.Shared.Next(3) + 1) * 5, MathF.PI / 4096f, vertical: true);
    }

    public void LaunchPlayer(string family, int speed, int damage, string boom)
    {
        Noise(space.Room);
        var dir = new Vector2(MathF.Cos(earYaw), MathF.Sin(earYaw));
        float reach = 0.35f;
        var start = ear + dir * (reach * MathF.Cos(aimPitch));
        float height = aimEye + reach * MathF.Sin(aimPitch);
        if (!LaunchAimed(start, height, dir, aimPitch, speed, damage, family, boom))
            PlayerShot(earYaw, damage, 0);
    }

    private bool Melee(int damage, float range, char puff, bool pullTarget)
    {
        Noise(space.Room);
        return Hitscan(ear, aimEye, earYaw, 0, range * DoomMap.Scale, damage, owner: -1,
            hurtPlayer: false, puff, melee: true, pullTarget, wallPuff: true, hitFlash: null);
    }

    private void PlayerShot(float yaw, int damage, float spread, bool vertical = false)
    {
        float angle = yaw;
        float pitch = aimPitch;
        if (spread > 0) angle += (Random.Shared.Next(256) - Random.Shared.Next(256)) * spread;
        if (vertical)
        {
            // Super shotgun slope spread is (P_Random()-P_Random())<<5.
            float slope = MathF.Tan(pitch) + (Random.Shared.Next(256) - Random.Shared.Next(256)) * 32f / 65536f;
            pitch = MathF.Atan(slope);
        }
        Hitscan(ear, aimEye, angle, pitch, 2048f * DoomMap.Scale, damage, owner: -1,
            hurtPlayer: false, puff: 'A', melee: false, pullTarget: false, wallPuff: true, hitFlash: null);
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
        if (body.Dir >= 0 && !body.Blocked)
        {
            var sprite = map.Sprites[body.Index];
            sprite.Angle = MathF.Atan2(Dirs[body.Dir].Y, Dirs[body.Dir].X);
            var position = sprite.Position;
            var elevation = sprite.Elevation;
            FillBlockers(body, player);
            if (!space.Steer(ref position, ref elevation, ref body.Area, Dirs[body.Dir] * (rate * dt),
                    body.Stats.WorldRadius, body.Stats.WorldHeight, 24f * DoomMap.Scale))
            {
                if (!TryOpen(body, Dirs[body.Dir])) body.Blocked = true;
            }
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
        else body.Think = 0;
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
        if (sprite.Family == "VILE" && TryRaise(body)) return;
        var aimPoint = TargetOf(body, player);
        bool seesTarget = body.Target < 0 ? sees : Sees(body, aimPoint);
        var aim = aimPoint - sprite.Position;
        float dist = ApproxDistance(aim);
        float melee = (44f + TargetRadius(body)) * DoomMap.Scale;
        if (seesTarget && DoomActors.MeleeState(sprite.Family) && dist < melee)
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
        Begin(body, !missile && map.Sprites[body.Index].Family == "SKEL" ? "Melee" : "Attack");
    }

    private static float ApproxDistance(Vector2 delta) =>
        Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) + .5f * Math.Min(Math.Abs(delta.X), Math.Abs(delta.Y));

    private bool WantsMissile(Body body, float dist)
    {
        float mapDist = dist / DoomMap.Scale - 64f;
        if (!DoomActors.MeleeState(map.Sprites[body.Index].Family)) mapDist -= 128f;
        var family = map.Sprites[body.Index].Family;
        if (family == "VILE" && mapDist > 896 || family == "SKEL" && mapDist < 196) return false;
        if (family is "SKEL" or "CYBR" or "SPID" or "SKUL") mapDist *= .5f;
        mapDist = Math.Min(mapDist, family == "CYBR" ? 160 : 200);
        if (mapDist <= 0f) return true;
        return Random.Shared.Next(256) >= (int)mapDist;
    }

    private void NewChaseDir(Body body, Vector2 player)
    {
        var sprite = map.Sprites[body.Index];
        var target = TargetOf(body, player);
        FillBlockers(body, player);
        var waypoint = space.ChasePoint(sprite.Position, target, body.Area,
            body.Stats.WorldRadius, body.Stats.WorldHeight);
        var aim = waypoint - sprite.Position;
        if (waypoint != target)
        {
            int best = (int)MathF.Round(-MathF.Atan2(aim.Y, aim.X) * 4 / MathF.PI) & 7;
            if (TryDir(body, best, -1))
            {
                body.MoveCount = Math.Clamp((int)(aim.Length() / (body.Stats.Speed * DoomMap.Scale)) - 1, 0, 4);
                return;
            }
        }
        int east = aim.X > 10f * DoomMap.Scale ? 0 : aim.X < -10f * DoomMap.Scale ? 4 : -1;
        int north = aim.Y < -10f * DoomMap.Scale ? 2 : aim.Y > 10f * DoomMap.Scale ? 6 : -1;
        int turn = body.Dir < 0 ? -1 : (body.Dir + 4) & 7;
        int diagonal = -1;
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
        var step = Dirs[dir] * (body.Stats.Speed * DoomMap.Scale);
        if (!space.Steer(ref position, ref elevation, ref area, step, body.Stats.WorldRadius, body.Stats.WorldHeight,
                24f * DoomMap.Scale))
        {
            if (!TryOpen(body, Dirs[dir])) return false;
            body.Dir = dir;
            body.MoveCount = Random.Shared.Next(16);
            body.Blocked = false;
            return true;
        }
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
        TryOpen(body, Vector2.Normalize(forward));
    }

    private bool TryOpen(Body body, Vector2 forward)
    {
        var sprite = map.Sprites[body.Index];
        return DoorMotion.Use(space.Doors.Values, sprite.Position, forward) ||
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
        if (noise) return !sprite.Ambush || sees;
        if (!sees) return false;
        if (dist <= 64f * DoomMap.Scale) return true;
        var aim = target - sprite.Position;
        float facing = MathF.Atan2(aim.Y, aim.X) - sprite.Angle;
        facing = MathF.Abs(MathF.Atan2(MathF.Sin(facing), MathF.Cos(facing)));
        return facing <= MathF.PI / 2f;
    }

    private void Strike(Body body)
    {
        var sprite = map.Sprites[body.Index];
        var aimPoint = TargetOf(body, ear);
        var aim = aimPoint - sprite.Position;
        float dist = aim.Length();
        if (dist < 0.001f) return;
        var dir = aim / dist;
        float melee = (44f + TargetRadius(body)) * DoomMap.Scale;
        sprite.Angle = MathF.Atan2(dir.Y, dir.X);
        if (sprite.Family == "SKUL") { StartCharge(body); return; }
        if (sprite.Family == "PAIN") { SpawnSoul(body, sprite.Angle); return; }
        if (sprite.Family == "VILE")
        {
            if (!Sees(body, aimPoint)) return;
            DamageTarget(body, 20);
            var fire = aimPoint - dir * (24 * DoomMap.Scale);
            Speaker.Play("BAREXP", fire, ear, earYaw);
            RadiusDamage(fire, 70, body.Index, body.Area);
            return;
        }
        if (body.Stats.Melee && ApproxDistance(aim) < melee && Sees(body, aimPoint) &&
            (sprite.Family != "SKEL" || body.Cycle.Name == "Melee"))
        {
            var (rolls, multiplier, sound) = sprite.Family switch
            {
                "SARG" => (10, 4, "SGTATK"),
                "SKEL" => (10, 6, "SKEPCH"),
                "HEAD" => (6, 10, ""),
                "BOS2" or "BOSS" => (8, 10, "CLAW"),
                _ => (8, 3, "CLAW")
            };
            Speaker.Play(sound, sprite.Position, ear, earYaw);
            DamageTarget(body, Random.Shared.Next(1, rolls + 1) * multiplier);
            return;
        }
        if (body.Cycle.Name == "Melee") return;
        if (sprite.Family == "POSS" || body.Stats.Ranged == Ranged.Hitscan)
        {
            Speaker.Play(sprite.Family == "POSS" ? "PISTOL" : body.Stats.AttackSound, sprite.Position, ear, earYaw);
            int pellets = sprite.Family is "SPOS" or "SPID" ? 3 : 1;
            for (int i = 0; i < pellets; i++)
                FirePellet(body, sprite, dir, Random.Shared.Next(1, 6) * 3);
            return;
        }
        if (body.Stats.Ranged == Ranged.Ball && body.Stats.Shot != null)
        {
            Speaker.Play(body.Stats.AttackSound, sprite.Position, ear, earYaw);
            if (sprite.Family == "FATT")
            {
                // FATSPREAD is ANG90/8. Each volley faces the target, then offsets.
                const float spread = MathF.PI / 16;
                if (body.Step == 1)
                {
                    Launch(body, sprite, dist, spread);
                    Launch(body, sprite, dist, 2 * spread);
                }
                else if (body.Step == 4)
                {
                    Launch(body, sprite, dist, -spread);
                    Launch(body, sprite, dist, -3 * spread);
                }
                else
                {
                    Launch(body, sprite, dist, -spread / 2);
                    Launch(body, sprite, dist, spread / 2);
                }
            }
            else Launch(body, sprite, dist, 0);
        }
    }

    private void FirePellet(Body body, Sprite sprite, Vector2 dir, int damage)
    {
        float spread = (Random.Shared.Next(256) - Random.Shared.Next(256)) * (MathF.PI / 2048f);
        float angle = MathF.Atan2(dir.Y, dir.X) + spread;
        float height = sprite.Elevation + body.Stats.WorldHeight * 0.6f;
        var aim = ear - sprite.Position;
        float pitch = MathF.Atan2(aimEye - height, Math.Max(aim.Length(), 0.01f));
        Hitscan(sprite.Position, height, angle, pitch, 2048f * DoomMap.Scale, damage, body.Index,
            hurtPlayer: true, puff: 'A', melee: false, pullTarget: false, wallPuff: true, hitFlash: null);
    }

    private bool Hitscan(Vector2 from, float height, float yaw, float pitch, float range, int damage,
        int owner, bool hurtPlayer, char puff, bool melee, bool pullTarget, bool wallPuff, string? hitFlash)
    {
        float flat = MathF.Cos(pitch);
        float rise = MathF.Sin(pitch);
        var dir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
        int area = space.Find(from);
        var pos = from;
        float z = height;
        float traveled = 0;
        const float step = 0.08f;
        while (traveled < range)
        {
            float slice = Math.Min(step, range - traveled);
            var next = pos + dir * (flat * slice);
            float nextZ = z + rise * slice;
            if (ShotActor(pos, next, z, nextZ, owner, hurtPlayer, out var body, out bool playerHit,
                    out var hitAt, out float hitZ))
            {
                if (playerHit)
                {
                    HurtPlayer(damage);
                    Splash(hitAt, hitZ, damage, blood: true);
                }
                else if (body != null)
                {
                    Hurt(body, damage, owner);
                    var victim = map.Sprites[body.Index];
                    float mark = Math.Clamp(hitZ, victim.Elevation + 0.2f,
                        victim.Elevation + body.Stats.WorldHeight);
                    if (hitFlash != null) Flash(victim.Position, mark, hitFlash);
                    else Splash(victim.Position, mark, damage, blood: true);
                    if (melee)
                    {
                        faceYaw = MathF.Atan2(victim.Position.Y - ear.Y, victim.Position.X - ear.X);
                        if (pullTarget)
                        {
                            var toward = victim.Position - ear;
                            if (toward.LengthSquared() > 0.0001f)
                                pull = Vector2.Normalize(toward) * 0.12f;
                        }
                    }
                }
                return true;
            }
            if (HitsWorld(pos, next, z, nextZ, ref area, out var normal, out float fraction, skyHits: true))
            {
                var at = Vector2.Lerp(pos, next, fraction);
                float hz = z + (nextZ - z) * fraction;
                at -= dir * (flat * 0.05f);
                hz -= rise * 0.05f;
                if (wallPuff) Splash(at, hz, 0, blood: false, puff, normal);
                return false;
            }
            pos = next;
            z = nextZ;
            traveled += slice;
        }
        return false;
    }

    private bool ShotActor(Vector2 from, Vector2 to, float start, float height, int owner, bool hurtPlayer,
        out Body? body, out bool playerHit, out Vector2 at, out float hitZ)
    {
        body = null;
        playerHit = false;
        at = to;
        hitZ = height;
        float best = 2f;
        var span = to - from;
        float length = span.Length();
        foreach (var candidate in bodies)
        {
            if (candidate.Index == owner || candidate.Mood == Mood.Death) continue;
            var sprite = map.Sprites[candidate.Index];
            if (!AlongShot(from, span, length, sprite.Position, candidate.Stats.WorldRadius + 0.08f,
                    start, height, sprite.Elevation, sprite.Elevation + candidate.Stats.WorldHeight,
                    out float along, out float z) || along >= best)
                continue;
            best = along;
            body = candidate;
            at = length < 1e-5f ? from : from + span * (along / Math.Max(length, 1e-5f));
            hitZ = z;
        }
        if (hurtPlayer && !Dead &&
            AlongShot(from, span, length, ear, 16f * DoomMap.Scale + 0.08f, start, height,
                playerFloor, playerFloor + 1.75f, out float playerAlong, out float playerZ) &&
            playerAlong < best)
        {
            body = null;
            playerHit = true;
            at = length < 1e-5f ? from : from + span * (playerAlong / Math.Max(length, 1e-5f));
            hitZ = playerZ;
            return true;
        }
        return body != null;
    }

    private static bool AlongShot(Vector2 from, Vector2 span, float length, Vector2 target, float radius,
        float start, float height, float low, float high, out float along, out float hitZ)
    {
        along = 0;
        hitZ = start;
        float t = length < 1e-5f ? 0 : Math.Clamp(Vector2.Dot(target - from, span) / (length * length), 0, 1);
        var closest = from + span * t;
        if (Vector2.DistanceSquared(closest, target) > radius * radius) return false;
        hitZ = start + (height - start) * t;
        if (hitZ < low - 0.05f || hitZ > high + 0.05f) return false;
        along = t * length;
        return along > 0.001f || length < 1e-5f;
    }

    private void Splash(Vector2 point, float elevation, int damage, bool blood, char puff = 'A',
        Vector3 normal = default)
    {
        EnsurePictures();
        string prefix = blood ? "BLUD" : "PUFF";
        char letter = blood ? damage <= 8 ? 'A' : damage <= 12 ? 'B' : 'C' : puff;
        char end = blood ? 'A' : puff == 'C' ? 'D' : 'D';
        int dir = blood && letter != 'A' ? -1 : 1;
        float tics = blood ? 8 : 4;
        int frames = blood ? letter - 'A' + 1 : end - letter + 1;
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, prefix);
        if (frame != null && frame.Length >= 5) frame = frame[..4] + letter + frame[5..];
        frame ??= prefix + letter + "0";
        map.Sprites.Add(new Sprite
        {
            Position = point,
            Elevation = elevation,
            Family = prefix,
            Frame = frame,
            Loose = true,
            BlastNormal = normal
        });
        fades.Add(new Fade
        {
            Index = map.Sprites.Count - 1,
            Life = frames * tics / 35f,
            Wait = tics / 35f,
            Family = prefix,
            Letter = letter,
            End = end,
            Dir = dir,
            Tics = tics
        });
    }

    private void Launch(Body owner, Sprite source, float distance, float spread)
    {
        EnsurePictures();
        string family = owner.Stats.Shot!;
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, family);
        if (frame == null) return;
        int multiplier = family switch
        {
            "BAL2" or "APLS" => 5,
            "BAL7" or "MANF" => 8,
            "FATB" => 10,
            "MISL" => 20,
            _ => 3
        };
        float angle = source.Angle + spread;
        float speed = owner.Stats.ShotSpeed * 35f * DoomMap.Scale;
        float height = source.Elevation + (family == "FATB" ? 48 : 32) * DoomMap.Scale;
        float target = owner.Target < 0 ? playerFloor : map.Sprites[owner.Target].Elevation;
        map.Sprites.Add(new Sprite
        {
            Position = source.Position,
            Elevation = height,
            Frame = frame,
            Family = family,
            Angle = angle,
            Loose = true
        });
        bolts.Add(new Bolt
        {
            Index = map.Sprites.Count - 1,
            Velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed,
            Rise = (target + .75f - height) * speed / Math.Max(distance, .5f),
            Damage = Random.Shared.Next(1, 9) * multiplier,
            Owner = owner.Index,
            Area = owner.Area,
            Life = 8,
            Tracer = family == "FATB" ? owner.Target : null,
            Boom = family is "FATB" or "MISL" ? "BAREXP" : "FIRXPL"
        });
    }

    private bool LaunchAimed(Vector2 from, float height, Vector2 dir, float pitch, int speed, int damage,
        string family = "MISL", string boom = "BAREXP")
    {
        EnsurePictures();
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, family);
        if (frame == null) return false;
        float pace = speed * 35f * DoomMap.Scale;
        float flat = MathF.Cos(pitch);
        map.Sprites.Add(new Sprite
        {
            Position = from,
            Elevation = height,
            Frame = frame,
            Family = family,
            Angle = MathF.Atan2(dir.Y, dir.X),
            Loose = true
        });
        bolts.Add(new Bolt
        {
            Index = map.Sprites.Count - 1,
            Velocity = dir * (pace * flat),
            Rise = pace * MathF.Sin(pitch),
            Damage = damage,
            Player = true,
            Boom = boom,
            Area = space.Find(from),
            Life = 4f
        });
        return true;
    }

    private bool Fly(Bolt bolt, float dt, Vector2 player, float feet)
    {
        var sprite = map.Sprites[bolt.Index];
        if (bolt.Tracer is int target) Track(bolt, sprite, target, dt);
        if (sprite.Family is "PLSS" or "BFS1")
        {
            int flight = sprite.Family == "PLSS" ? 6 : 4;
            sprite.Frame = sprite.Family + ((((int)((8 - bolt.Life) * 35 / flight) & 1) == 0) ? "A0" : "B0");
        }
        else if (sprite.Family != "MISL")
        {
            int tics = sprite.Family switch { "FATB" => 2, "APLS" => 5, _ => 4 };
            sprite.Frame = sprite.Family + (((int)((8 - bolt.Life) * 35 / tics) & 1) == 0 ? "A" : "B");
        }
        bolt.Life -= dt;
        if (bolt.Life <= 0)
        {
            Boom(bolt, sprite.Position);
            return false;
        }
        var step = bolt.Velocity * dt;
        float rise = bolt.Rise * dt;
        int parts = Math.Max(1, (int)MathF.Ceiling(MathF.Max(step.Length(), MathF.Abs(rise)) / 0.12f));
        var delta = step / parts;
        float climb = rise / parts;
        for (int i = 0; i < parts; i++)
        {
            var next = sprite.Position + delta;
            float height = sprite.Elevation + climb;
            if (HitsWorld(sprite.Position, next, sprite.Elevation, height, ref bolt.Area,
                    out var normal, out float fraction))
            {
                sprite.Position = Vector2.Lerp(sprite.Position, next, fraction);
                sprite.Elevation += climb * fraction;
                sprite.BlastNormal = normal;
                Boom(bolt, sprite.Position);
                return false;
            }
            sprite.Position = next;
            sprite.Elevation = height;
            if (HitsActor(bolt, sprite, player, feet))
            {
                Boom(bolt, sprite.Position);
                return false;
            }
        }
        return true;
    }

    private bool HitsWorld(Vector2 from, Vector2 to, float start, float height, ref int area,
        out Vector3 normal, out float fraction, bool skyHits = false)
    {
        normal = Vector3.Zero;
        fraction = 1;
        area = space.Find(from, area);
        if (area < 0) return true;
        var sector = map.Sectors[area];
        if (height <= sector.Floor && height < start)
        {
            normal = Vector3.UnitY;
            fraction = Math.Clamp((sector.Floor - start) / (height - start), 0, 1);
        }
        if ((skyHits || !sector.Sky) && height >= sector.Ceiling && height > start)
        {
            normal = -Vector3.UnitY;
            fraction = Math.Clamp((sector.Ceiling - start) / (height - start), 0, 1);
        }
        foreach (var edge in sector.Edges)
        {
            if (!Crosses(from, to, map.Vertices[edge.A], map.Vertices[edge.B], out float t) ||
                t > fraction || Opens(area, edge, start + (height - start) * t)) continue;
            normal = WallNormal(edge, from);
            fraction = t;
        }
        if (normal != Vector3.Zero) return true;
        int next = space.Find(to, area);
        if (next < 0) return true;
        var room = map.Sectors[next];
        if (height <= room.Floor + 0.02f)
        {
            normal = Vector3.UnitY;
            return true;
        }
        if ((skyHits || !room.Sky) && height >= room.Ceiling - 0.02f)
        {
            normal = -Vector3.UnitY;
            return true;
        }
        area = next;
        return false;
    }

    private Vector3 WallNormal(Edge edge, Vector2 from)
    {
        var a = map.Vertices[edge.A];
        var b = map.Vertices[edge.B];
        var along = b - a;
        var normal = new Vector2(-along.Y, along.X);
        if (normal.LengthSquared() < 1e-8f) return Vector3.UnitY;
        normal = Vector2.Normalize(normal);
        if (Vector2.Dot(normal, from - a) < 0) normal = -normal;
        return new Vector3(normal.X, 0, normal.Y);
    }

    private bool Opens(int area, Edge edge, float height)
    {
        Sector? other = null;
        foreach (var owner in map.Owners(edge))
            if (owner != map.Sectors[area]) other = owner;
        if (other == null) return false;
        if (space.Doors.TryGetValue(edge, out var door) && door.Open < 0.2f) return false;
        var here = map.Sectors[area];
        float low = Math.Max(here.Floor, other.Floor);
        float high = Math.Min(here.Sky ? 1e6f : here.Ceiling, other.Sky ? 1e6f : other.Ceiling);
        if (map.Opening(edge) is { } window)
        {
            low = Math.Max(low, window.Sill);
            high = Math.Min(high, window.Lintel);
        }
        return height > low + 0.02f && height < high - 0.02f;
    }

    private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float fraction)
    {
        static float Cross(Vector2 p, Vector2 q) => p.X * q.Y - p.Y * q.X;
        float determinant = Cross(b - a, d - c);
        fraction = 0;
        if (MathF.Abs(determinant) < 1e-9f) return false;
        fraction = Cross(c - a, d - c) / determinant;
        float along = Cross(c - a, b - a) / determinant;
        return fraction is > 0 and <= 1 && along is >= 0 and <= 1;
    }

    private bool HitsActor(Bolt bolt, Sprite sprite, Vector2 player, float feet)
    {
        foreach (var body in bodies)
        {
            if (body.Index == bolt.Owner || body.Mood == Mood.Death) continue;
            var target = map.Sprites[body.Index];
            float gap = Vector2.DistanceSquared(target.Position, sprite.Position);
            float shot = sprite.Family is "PLSS" or "BFS1" ? 13f : sprite.Family == "MISL" ? 11f : 6f;
            float need = body.Stats.WorldRadius + shot * DoomMap.Scale;
            if (gap >= need * need) continue;
            if (sprite.Elevation < target.Elevation - 0.1f ||
                sprite.Elevation > target.Elevation + body.Stats.WorldHeight) continue;
            if (bolt.Owner >= 0)
            {
                var family = map.Sprites[bolt.Owner].Family;
                if (family == target.Family ||
                    (family is "BOSS" or "BOS2" && target.Family is "BOSS" or "BOS2")) return true;
            }
            Hurt(body, bolt.Damage, bolt.Owner);
            return true;
        }
        if (bolt.Player) return false;
        float playerNeed = 22f * DoomMap.Scale;
        if (Vector2.DistanceSquared(player, sprite.Position) < playerNeed * playerNeed &&
            sprite.Elevation >= feet && sprite.Elevation <= feet + 1.8f)
        {
            HurtPlayer(bolt.Damage);
            return true;
        }
        return false;
    }

    private void Boom(Bolt bolt, Vector2 at)
    {
        var sprite = map.Sprites[bolt.Index];
        Speaker.Play(bolt.Boom, at, ear, earYaw);
        if (sprite.Family is "BAL1" or "BAL2" or "BAL7")
        {
            sprite.Frame = sprite.Family + "C0";
            fades.Add(new Fade { Index = bolt.Index, Life = 0.2f });
            return;
        }
        if (sprite.Family == "MISL") RadiusDamage(at, 128, bolt.Owner, bolt.Area);
        if (sprite.Family == "MISL" && ShowBlast(bolt.Index, "MISL", 'B'))
        {
            blasts.Add(new Blast { Index = bolt.Index, Step = 0, Wait = 8f / 35f, Family = "MISL", First = 'B', Last = 2 });
            return;
        }
        if (sprite.Family == "MANF" && ShowBlast(bolt.Index, "MISL", 'B'))
        {
            blasts.Add(new Blast { Index = bolt.Index, Step = 0, Wait = 8f / 35f, Family = "MISL", First = 'B', Last = 2 });
            return;
        }
        if (sprite.Family == "PLSS" && ShowBlast(bolt.Index, "PLSE", 'A'))
        {
            blasts.Add(new Blast { Index = bolt.Index, Step = 0, Wait = 4f / 35f, Family = "PLSE", First = 'A', Last = 4 });
            return;
        }
        if (sprite.Family == "BFS1" && ShowBlast(bolt.Index, "BFE1", 'A'))
        {
            blasts.Add(new Blast
            {
                Index = bolt.Index, Step = 0, Wait = 4f / 35f, Family = "BFE1", First = 'A', Last = 5,
                Spray = true, Angle = sprite.Angle
            });
            return;
        }
        sprite.Hidden = true;
    }

    private bool ShowBlast(int index, string family, char letter)
    {
        EnsurePictures();
        string frame = family + letter + "0";
        if (pictures == null || !DoomSprites.TryLump(pictures, frame, out _)) return false;
        var sprite = map.Sprites[index];
        sprite.Family = family;
        sprite.Frame = frame;
        sprite.Hidden = false;
        return true;
    }

    private void AdvanceBlasts(float dt)
    {
        for (int i = blasts.Count - 1; i >= 0; i--)
        {
            var blast = blasts[i];
            blast.Wait -= dt;
            if (blast.Wait > 0) continue;
            blast.Step++;
            if (blast.Spray && blast.Step == 2)
                Spray(blast.Angle);
            if (blast.Step > blast.Last || !ShowBlast(blast.Index, blast.Family, (char)(blast.First + blast.Step)))
            {
                map.Sprites[blast.Index].Hidden = true;
                blasts.RemoveAt(i);
                continue;
            }
            blast.Wait = blast.Family == "MISL" ? (blast.Step == 1 ? 6f : 4f) / 35f : 4f / 35f;
        }
    }

    private void Spray(float angle)
    {
        // Tracers leave the player, 45 degrees either side of the firing angle.
        for (int i = 0; i < 40; i++)
        {
            float shotAngle = angle - MathF.PI / 4f + i * (MathF.PI / 80f);
            int damage = 0;
            for (int roll = 0; roll < 15; roll++) damage += Random.Shared.Next(1, 9);
            Hitscan(ear, aimEye, shotAngle, aimPitch, 1024f * DoomMap.Scale, damage, owner: -1,
                hurtPlayer: false, puff: 'A', melee: false, pullTarget: false,
                wallPuff: false, hitFlash: "BFE2");
        }
    }

    private void Flash(Vector2 point, float elevation, string family)
    {
        EnsurePictures();
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, family);
        map.Sprites.Add(new Sprite
        {
            Position = point,
            Elevation = elevation,
            Family = family,
            Frame = frame ?? family + "A0",
            Loose = true
        });
        fades.Add(new Fade
        {
            Index = map.Sprites.Count - 1,
            Life = 16f / 35f,
            Wait = 4f / 35f,
            Family = family,
            Letter = 'A',
            End = 'D',
            Dir = 1,
            Tics = 4
        });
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
            if (attacker == "VILE") source = -2;
        }
        if (source != -2 && source != body.Index && (body.Threshold == 0 || sprite.Family == "VILE"))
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
            string? drop = sprite.Family switch
            {
                "POSS" or "SSWV" => "CLIP",
                "SPOS" => "SHOT",
                "CPOS" => "MGUN",
                _ => null
            };
            if (drop != null) Drop(sprite, drop);
            if (!body.HasCycle) body.Solid = false;
            return;
        }
        if (body.Mood != Mood.Charge && Random.Shared.Next(256) < body.Stats.Pain)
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

    private void Drop(Sprite owner, string family)
    {
        EnsurePictures();
        string? frame = pictures == null ? null : DoomSprites.FindFrame(pictures, family);
        map.Sprites.Add(new Sprite
        {
            Position = owner.Position,
            Elevation = owner.Elevation,
            Family = family,
            Frame = frame ?? family + "A0",
            Dropped = true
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
        while (tick == Tick.Next) tick = Advance(body, 0);
        if (body.Mood == Mood.Death && !DoomActors.Classic(map.Sprites[body.Index].Family) &&
            body.Step >= Math.Max(1, body.Cycle.Steps.Length / 2))
            body.Solid = false;
        if (tick != Tick.Done) return;
        if (body.Mood == Mood.Death)
        {
            map.Sprites[body.Index].Hidden = true;
            body.HasCycle = false;
        }
        if (body.Mood is Mood.Attack or Mood.Pain or Mood.Raise)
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
        var family = map.Sprites[body.Index].Family;
        if (body.Mood == Mood.Attack && family is "CPOS" or "SPID" or "BSPI" or "SSWV")
        {
            // A_CPosRefire keeps firing when P_Random < 40, even if the target is gone.
            // Spider and arachnotron use the same check with a threshold of 10.
            int keep = family is "SPID" or "BSPI" ? 10 : 40;
            if (Random.Shared.Next(256) >= keep &&
                ((body.Target < 0 && Dead) || !Sees(body, TargetOf(body, ear)))) return Tick.Done;
            body.Step = 1;
            Show(body);
            return Tick.Next;
        }
        if (body.Cycle.Loop && body.Mood != Mood.Attack)
        {
            body.Step = body.Mood == Mood.Charge ? 2 : 0;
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
        Show(body);
    }

    private void Show(Body body)
    {
        if (!body.HasCycle || body.Cycle.Steps.Length == 0) return;
        map.Sprites[body.Index].Frame = body.Cycle.Steps[body.Step].Frame;
        var family = map.Sprites[body.Index].Family;
        if (family == "SKEL" && body.Cycle.Name == "Melee" && body.Step == 1)
            Speaker.Play("SKESWG", map.Sprites[body.Index].Position, ear, earYaw);
        if (family == "VILE" && body.Mood == Mood.Attack && body.Step == 0)
            Speaker.Play("VILATK", map.Sprites[body.Index].Position, ear, earYaw);
        if (body.Mood == Mood.Attack)
        {
            int first = body.Cycle.Name == "Melee" ? 3 : DoomActors.AttackFrame(family);
            if (body.Step == first || (family, body.Step) is
                ("CPOS" or "SPID", 2) or ("SSWV", 4) or ("CYBR", 3 or 5) or ("FATT", 4 or 7))
                Strike(body);
            return;
        }
        if (body.Mood != Mood.Death) return;
        if (family == "PAIN" && body.Step == 4)
            for (int i = 1; i <= 3; i++) SpawnSoul(body, map.Sprites[body.Index].Angle + i * MathF.PI / 2);
        if (!DoomActors.Classic(family)) return;
        bool gib = body.Cycle.Name == "Gib";
        if (body.Step == 1)
            Speaker.Play(gib ? "SLOP" : DoomActors.DeathSound(family), map.Sprites[body.Index].Position, ear, earYaw);
        int fall = family == "TROO" ? 3 : 2;
        if (body.Step == fall) body.Solid = false;
    }

    private void Stick()
    {
        for (int index = 0; index < map.Sprites.Count; index++)
        {
            var sprite = map.Sprites[index];
            if (sprite.Hidden || sprite.Loose) continue;
            var body = bodies.Find(candidate => candidate.Index == index);
            if (body != null && DoomActors.Floats(sprite.Family) && body.Mood is not (Mood.Death or Mood.Raise))
            {
                Hover(body);
                continue;
            }
            int area = space.Find(sprite.Position);
            if (area >= 0) sprite.Elevation = map.Sectors[area].Floor;
        }
    }

    private static void EnsurePictures()
    {
        ActiveWad.EnsureDefault();
        if (pictureGeneration == ActiveWad.Generation) return;
        pictures = ActiveWad.File;
        pictureGeneration = ActiveWad.Generation;
    }
}

using System.Numerics;

namespace Doomrender;

internal sealed partial class Encounter
{
    private void DamageTarget(Body source, int damage)
    {
        if (source.Target < 0) HurtPlayer(damage);
        else if (bodies.Find(b => b.Index == source.Target) is { } victim)
            Hurt(victim, damage, source.Index);
    }

    private void RadiusDamage(Vector2 center, int power, int owner, int area = -1)
    {
        // A rocket that stops on a wall can land outside every sector polygon.
        // The player rocket has no owner sprite, so the fallback must not index the list.
        if (area < 0) area = space.Find(center);
        if (area < 0 && (uint)owner < (uint)map.Sprites.Count)
            area = space.Find(map.Sprites[owner].Position);
        if (area < 0) area = space.Find(ear);
        if (area < 0) return;
        int Damage(Vector2 point, int radius)
        {
            var delta = Vector2.Abs(center - point);
            int distance = (int)(Math.Max(delta.X, delta.Y) / DoomMap.Scale);
            int damage = power - Math.Max(0, distance - radius);
            return damage > 0 && Hearing.Sight(map, portals, area, center, point, space.OpenBetween)
                ? damage : 0;
        }
        HurtPlayer(Damage(ear, 16));
        foreach (var body in bodies)
        {
            var sprite = map.Sprites[body.Index];
            if (body.Mood == Mood.Death || sprite.Family is "CYBR" or "SPID") continue;
            Hurt(body, Damage(sprite.Position, body.Stats.Radius), owner);
        }
    }

    private void Track(Bolt bolt, Sprite missile, int target, float dt)
    {
        if (target < 0 ? Dead : HealthOf(target) <= 0) { bolt.Tracer = null; return; }
        bolt.TurnWait -= dt;
        if (bolt.TurnWait > 0) return;
        bolt.TurnWait += 4f / 35;
        var aim = (target < 0 ? ear : map.Sprites[target].Position) - missile.Position;
        float height = (target < 0 ? playerFloor : map.Sprites[target].Elevation) + 40 * DoomMap.Scale;
        float error = MathF.Atan2(aim.Y, aim.X) - missile.Angle;
        // TRACEANGLE is 0x0c000000, three sixty-fourths of a full turn.
        const float turn = MathF.Tau * 3 / 64;
        missile.Angle += Math.Clamp(MathF.IEEERemainder(error, MathF.Tau), -turn, turn);
        float speed = bolt.Velocity.Length();
        bolt.Velocity = new Vector2(MathF.Cos(missile.Angle), MathF.Sin(missile.Angle)) * speed;
        float slope = (height - missile.Elevation) * speed / Math.Max(.1f, aim.Length());
        const float adjust = 35 * DoomMap.Scale / 8;
        bolt.Rise += Math.Clamp(slope - bolt.Rise, -adjust, adjust);
    }

    private void SpawnSoul(Body owner, float angle)
    {
        EnsurePictures();
        if (pictures == null || !DoomActors.TryGet("SKUL", out var stats) ||
            DoomSprites.FindFrame(pictures, "SKUL") is not { } frame ||
            bodies.Count(b => b.Mood != Mood.Death && map.Sprites[b.Index].Family == "SKUL") >= 21) return;
        var source = map.Sprites[owner.Index];
        var pos = source.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) *
            (4 + 1.5f * (owner.Stats.Radius + stats.Radius)) * DoomMap.Scale;
        int area = space.Find(pos);
        if (area < 0 || !Sees(owner, pos) || !CanStand(pos, area, stats)) return;
        var aim = TargetOf(owner, ear) - pos;
        if (aim.LengthSquared() < .0001f) return;
        var soul = new Body
        {
            Index = map.Sprites.Count, Area = area, Stats = stats, Health = stats.Health,
            Target = owner.Target, Woke = true, Reaction = 0
        };
        map.Sprites.Add(new Sprite
        {
            Position = pos, Elevation = map.Sectors[area].Floor + 8 * DoomMap.Scale, Family = "SKUL", Frame = frame
        });
        bodies.Add(soul);
        StartCharge(soul);
    }

    private void StartCharge(Body body)
    {
        var sprite = map.Sprites[body.Index];
        var aim = TargetOf(body, ear) - sprite.Position;
        if (aim.LengthSquared() < .0001f) aim = new Vector2(MathF.Cos(sprite.Angle), MathF.Sin(sprite.Angle));
        var direction = Vector2.Normalize(aim);
        float targetFeet = body.Target < 0 ? playerFloor : map.Sprites[body.Target].Elevation;
        float targetHeight = body.Target < 0 ? 56 * DoomMap.Scale :
            bodies.Find(candidate => candidate.Index == body.Target)?.Stats.WorldHeight ?? 56 * DoomMap.Scale;
        float dist = Math.Max(1f, ApproxDistance(aim) / (20 * DoomMap.Scale));
        body.Mood = Mood.Charge;
        body.Charge = direction * (20 * 35 * DoomMap.Scale);
        body.Rise = (targetFeet + targetHeight * .5f - sprite.Elevation) / dist * 35;
        sprite.Angle = MathF.Atan2(direction.Y, direction.X);
        Speaker.Play("SKLATK", sprite.Position, ear, earYaw);
    }

    private void Charge(Body body, float dt)
    {
        var sprite = map.Sprites[body.Index];
        int steps = Math.Max(1, (int)MathF.Ceiling(dt * 140));
        var delta = body.Charge * (dt / steps);
        float climb = body.Rise * dt / steps;
        space.Blockers([]);
        for (int i = 0; i < steps; i++)
        {
            var point = sprite.Position;
            float floor = sprite.Elevation;
            int area = body.Area;
            if (!space.Steer(ref point, ref floor, ref area, delta, body.Stats.WorldRadius,
                body.Stats.WorldHeight) || Vector2.DistanceSquared(point, sprite.Position + delta) > .00001f)
                break;
            float height = sprite.Elevation + climb;
            var sector = map.Sectors[area];
            float roof = sector.Sky ? height + body.Stats.WorldHeight : sector.Ceiling;
            if (height < sector.Floor || height + body.Stats.WorldHeight > roof) break;
            if (Vector2.Distance(point, ear) <= body.Stats.WorldRadius + 16 * DoomMap.Scale &&
                height < playerFloor + 1.8f && height + body.Stats.WorldHeight > playerFloor)
            {
                HurtPlayer(3 * Random.Shared.Next(1, 9));
                break;
            }
            var victim = bodies.Find(b => b != body && b.Solid &&
                Vector2.Distance(point, map.Sprites[b.Index].Position) <= body.Stats.WorldRadius + b.Stats.WorldRadius &&
                height < map.Sprites[b.Index].Elevation + b.Stats.WorldHeight &&
                height + body.Stats.WorldHeight > map.Sprites[b.Index].Elevation);
            if (victim != null)
            {
                Hurt(victim, 3 * Random.Shared.Next(1, 9), body.Index);
                break;
            }
            (sprite.Position, sprite.Elevation, body.Area) = (point, height, area);
            if (i != steps - 1) continue;
            body.Tics += dt * 35;
            sprite.Frame = ((int)(body.Tics / 4) & 1) == 0 ? "SKULD" : "SKULC";
            return;
        }
        body.Dir = -1;
        body.Rise = 0;
        body.Mood = Mood.Chase;
        Begin(body, "Walk");
    }

    private void Hover(Body body)
    {
        var sprite = map.Sprites[body.Index];
        int area = body.Area >= 0 ? body.Area : space.Find(sprite.Position);
        if (area < 0) return;
        var sector = map.Sectors[area];
        float roof = sector.Sky ? sector.Floor + 8f : sector.Ceiling;
        float ceiling = roof - body.Stats.WorldHeight;
        if (ceiling < sector.Floor) { sprite.Elevation = sector.Floor; return; }
        if (body.Mood == Mood.Charge)
        {
            sprite.Elevation = Math.Clamp(sprite.Elevation, sector.Floor, ceiling);
            return;
        }
        float want = body.Target < 0 && !body.Woke
            ? sector.Floor + Math.Max(0, ceiling - sector.Floor) * .35f
            : (body.Target < 0 ? playerFloor : map.Sprites[body.Target].Elevation);
        want = Math.Clamp(want, sector.Floor, ceiling);
        // FLOATSPEED is 4 map units per tic.
        float step = 4 * 35 * DoomMap.Scale * stepTime;
        sprite.Elevation += Math.Clamp(want - sprite.Elevation, -step, step);
    }

    private bool CanStand(Vector2 point, int area, ActorStats stats)
    {
        if (area < 0 || Vector2.Distance(point, ear) < stats.WorldRadius + WalkSpace.Radius) return false;
        foreach (var other in bodies)
            if (other.Solid && Vector2.Distance(point, map.Sprites[other.Index].Position) <
                stats.WorldRadius + other.Stats.WorldRadius) return false;
        var sector = map.Sectors[area];
        if (!sector.Sky && sector.Ceiling - sector.Floor < stats.WorldHeight) return false;
        space.Blockers([]);
        return space.Clear(point, sector.Floor, stats.WorldRadius, stats.WorldHeight, area);
    }

    private bool TryRaise(Body healer)
    {
        var source = map.Sprites[healer.Index];
        var ahead = healer.Dir >= 0 ? Dirs[healer.Dir] :
            new Vector2(MathF.Cos(source.Angle), MathF.Sin(source.Angle));
        var probe = source.Position + ahead * (healer.Stats.Speed * DoomMap.Scale);
        foreach (var corpse in bodies)
        {
            if (corpse.Mood != Mood.Death || !corpse.HasCycle || corpse.Cycle.Steps[corpse.Step].Tics != -1)
                continue;
            var sprite = map.Sprites[corpse.Index];
            float reach = (healer.Stats.Radius + corpse.Stats.Radius) * DoomMap.Scale;
            if (MathF.Abs(sprite.Position.X - probe.X) > reach || MathF.Abs(sprite.Position.Y - probe.Y) > reach ||
                !CanStand(sprite.Position, corpse.Area, corpse.Stats) ||
                !DoomCycles.For(sprite).Any(c => c.Name == "Raise")) continue;
            healer.Mood = corpse.Mood = Mood.Raise;
            corpse.Health = corpse.Stats.Health;
            corpse.Solid = true;
            corpse.Target = corpse.Dir = -1;
            corpse.Threshold = corpse.MoveCount = 0;
            corpse.JustHit = corpse.JustAttacked = corpse.Blocked = false;
            Begin(healer, "Heal");
            Begin(corpse, "Raise");
            Speaker.Play("SLOP", sprite.Position, ear, earYaw);
            return true;
        }
        return false;
    }
}

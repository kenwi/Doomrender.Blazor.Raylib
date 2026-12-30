namespace Doomrender;

// Player weapon overlay: raise, lower, fire, and muzzle flash.
internal sealed class Arsenal
{
    private const float Top = 32;
    private const float Bottom = 128;
    private readonly bool[] owned = new bool[9];
    private readonly int[] ammo = new int[5];
    private WeaponId ready = WeaponId.Pistol;
    private WeaponId pending = WeaponId.Pistol;
    private WeaponStep[] sequence = [];
    private int step;
    private float wait;
    private float flashWait;
    private int flashStep = -1;
    private bool flashOnce;
    private float sy = Top;
    private bool lowering;
    private bool raising;
    private bool attacking;
    private bool attackDown;
    private bool accurate = true;
    private float idle;
    private float sawIdle;

    public Arsenal()
    {
        owned[(int)WeaponId.Fist] = true;
        owned[(int)WeaponId.Pistol] = true;
        ammo[(int)AmmoKind.Bullets] = 50;
    }

    public string WeaponFrame { get; private set; } = "PISGA0";
    public string? FlashFrame { get; private set; }
    public float OffsetY => sy;
    public WeaponId Ready => ready;
    public int Ammo => DoomWeapons.Of(ready).Ammo == AmmoKind.None ? -1 : ammo[(int)DoomWeapons.Of(ready).Ammo];

    public void Select(int key)
    {
        WeaponId? choice = key switch
        {
            1 => SlotOne(),
            2 => WeaponId.Pistol,
            3 => SlotThree(),
            4 => WeaponId.Chaingun,
            5 => WeaponId.Rocket,
            6 => WeaponId.Plasma,
            7 => WeaponId.Bfg,
            _ => null
        };
        if (choice is not { } weapon || !owned[(int)weapon] || weapon == ready) return;
        pending = weapon;
    }

    public bool Give(WeaponId weapon, bool dropped = false)
    {
        bool had = owned[(int)weapon];
        owned[(int)weapon] = true;
        var def = DoomWeapons.Of(weapon);
        int before = def.Ammo == AmmoKind.None ? 0 : ammo[(int)def.Ammo];
        int clips = dropped && weapon is WeaponId.Shotgun or WeaponId.Chaingun ? 1 : DoomWeapons.GiftClips(weapon);
        if (def.Ammo != AmmoKind.None)
            Add(def.Ammo, clips * DoomWeapons.ClipSize(def.Ammo));
        if (!had) pending = weapon;
        int after = def.Ammo == AmmoKind.None ? 0 : ammo[(int)def.Ammo];
        return !had || after > before;
    }

    public bool GiveAmmo(AmmoKind kind, int clips)
    {
        int before = ammo[(int)kind];
        Add(kind, clips * DoomWeapons.ClipSize(kind));
        return ammo[(int)kind] > before;
    }

    public void GiveAll()
    {
        for (int i = 0; i < owned.Length; i++) owned[i] = true;
        ammo[(int)AmmoKind.Bullets] = DoomWeapons.MaxAmmo(AmmoKind.Bullets);
        ammo[(int)AmmoKind.Shells] = DoomWeapons.MaxAmmo(AmmoKind.Shells);
        ammo[(int)AmmoKind.Rockets] = DoomWeapons.MaxAmmo(AmmoKind.Rockets);
        ammo[(int)AmmoKind.Cells] = DoomWeapons.MaxAmmo(AmmoKind.Cells);
    }

    public void Advance(float dt, bool fire, bool dead, Encounter fight)
    {
        if (dead)
        {
            fire = false;
            pending = ready;
        }
        float tics = dt * 35f;
        idle += tics;
        if (!fire) attackDown = false;
        while (tics > 0)
        {
            float slice = Math.Min(tics, 1f);
            Step(slice, fire, fight);
            tics -= slice;
        }
        Show(fight);
    }

    private void Step(float slice, bool fire, Encounter fight)
    {
        if (lowering)
        {
            flashStep = -1;
            sy += 6 * slice;
            if (sy < Bottom) return;
            sy = Bottom;
            lowering = false;
            ready = pending;
            raising = true;
            attacking = false;
            sequence = [];
            if (ready == WeaponId.Chainsaw) Speaker.Play("SAWUP", fight.Ear, fight.Ear, fight.EarYaw);
            return;
        }
        if (raising)
        {
            sy -= 6 * slice;
            if (sy > Top) return;
            sy = Top;
            raising = false;
            return;
        }
        AdvanceFlash(slice);
        if (attacking)
        {
            wait -= slice;
            while (attacking && wait <= 0)
            {
                step++;
                if (step >= sequence.Length)
                {
                    attacking = false;
                    sequence = [];
                    break;
                }
                Enter(sequence[step], fire, fight);
            }
            return;
        }
        if (pending != ready)
        {
            lowering = true;
            return;
        }
        if (fire && (DoomWeapons.Of(ready).AutoFire || !attackDown))
        {
            attackDown = true;
            if (!HasAmmo())
            {
                pending = Fallback();
                lowering = true;
                return;
            }
            attacking = true;
            sequence = DoomWeapons.Of(ready).Attack;
            step = 0;
            wait = 0;
            Enter(sequence[0], fire, fight);
            while (attacking && wait <= 0)
            {
                step++;
                if (step >= sequence.Length)
                {
                    attacking = false;
                    sequence = [];
                    break;
                }
                Enter(sequence[step], fire, fight);
            }
            return;
        }
        sy = Top;
    }

    private void Enter(WeaponStep current, bool fire, Encounter fight)
    {
        wait += Math.Max(current.Tics, 0);
        switch (current.Cue)
        {
            case WeaponCue.Punch: fight.Punch(); break;
            case WeaponCue.Saw: fight.Saw(); break;
            case WeaponCue.Pistol:
                Spend(1);
                StartFlash(0, once: true);
                Speaker.Play("PISTOL", fight.Ear, fight.Ear, fight.EarYaw);
                fight.Bullets(1, accurate);
                accurate = false;
                break;
            case WeaponCue.Shotgun:
                Spend(1);
                StartFlash(0, once: false);
                Speaker.Play("SHOTGN", fight.Ear, fight.Ear, fight.EarYaw);
                fight.Shotgun();
                break;
            case WeaponCue.Super:
                Spend(2);
                StartFlash(0, once: false);
                Speaker.Play("DSHTGN", fight.Ear, fight.Ear, fight.EarYaw);
                fight.SuperShot();
                break;
            case WeaponCue.Chaingun:
                if (ammo[(int)AmmoKind.Bullets] <= 0) break;
                Spend(1);
                StartFlash(current.Frame == "CHGGA0" ? 0 : 1, once: true);
                Speaker.Play("PISTOL", fight.Ear, fight.Ear, fight.EarYaw);
                fight.Bullets(1, accurate);
                accurate = false;
                break;
            case WeaponCue.Flash: StartFlash(0, once: false); break;
            case WeaponCue.Missile:
                Spend(1);
                Speaker.Play("RLAUNC", fight.Ear, fight.Ear, fight.EarYaw);
                fight.LaunchPlayer("MISL", 20, (Random.Shared.Next(8) + 1) * 20, "BAREXP");
                break;
            case WeaponCue.Plasma:
                Spend(1);
                StartFlash(Random.Shared.Next(2), once: true);
                Speaker.Play("PLASMA", fight.Ear, fight.Ear, fight.EarYaw);
                fight.LaunchPlayer("PLSS", 25, (Random.Shared.Next(8) + 1) * 5, "FIRXPL");
                break;
            case WeaponCue.BfgSound: Speaker.Play("BFG", fight.Ear, fight.Ear, fight.EarYaw); break;
            case WeaponCue.Bfg:
                Spend(40);
                fight.LaunchPlayer("BFS1", 25, (Random.Shared.Next(8) + 1) * 100, "RXPLOD");
                break;
            case WeaponCue.Open: Speaker.Play("DBOPN", fight.Ear, fight.Ear, fight.EarYaw); break;
            case WeaponCue.Load: Speaker.Play("DBLOAD", fight.Ear, fight.Ear, fight.EarYaw); break;
            case WeaponCue.Close: Speaker.Play("DBCLS", fight.Ear, fight.Ear, fight.EarYaw); break;
            case WeaponCue.Reload:
                if (!HasAmmo())
                {
                    pending = Fallback();
                    attacking = false;
                    lowering = true;
                }
                break;
            case WeaponCue.Refire:
                accurate = false;
                if (fire && pending == ready && HasAmmo() && (DoomWeapons.Of(ready).AutoFire || !attackDown))
                {
                    // Held fire skips the pause and starts the next shot immediately.
                    attackDown = true;
                    attacking = true;
                    sequence = DoomWeapons.Of(ready).Attack;
                    step = 0;
                    wait = 0;
                    Enter(sequence[0], fire, fight);
                }
                else
                {
                    // Released fire stays on the pause frame until its tics run out.
                    accurate = true;
                    if (!HasAmmo())
                    {
                        attacking = false;
                        sequence = [];
                        pending = Fallback();
                        lowering = true;
                    }
                }
                break;
        }
    }

    private void AdvanceFlash(float slice)
    {
        if (flashStep < 0) return;
        flashWait -= slice;
        if (flashWait > 0) return;
        var flash = DoomWeapons.Of(ready).Flash;
        if (flashOnce || flashStep + 1 >= flash.Length)
        {
            flashStep = -1;
            return;
        }
        flashStep++;
        flashWait += flash[flashStep].Tics;
    }

    private void Show(Encounter fight)
    {
        var def = DoomWeapons.Of(ready);
        if (attacking && step < sequence.Length) WeaponFrame = sequence[step].Frame;
        else
        {
            bool flip = def.ReadyTics > 1 && ((int)(idle / def.ReadyTics) & 1) == 1;
            WeaponFrame = flip ? def.ReadyB : def.ReadyA;
        }
        FlashFrame = flashStep >= 0 && flashStep < def.Flash.Length ? def.Flash[flashStep].Frame : null;
        if (ready != WeaponId.Chainsaw || attacking || lowering || raising) return;
        if (idle - sawIdle < 32) return;
        sawIdle = idle;
        Speaker.Play("SAWIDL", fight.Ear, fight.Ear, fight.EarYaw);
    }

    private void StartFlash(int index, bool once)
    {
        var flash = DoomWeapons.Of(ready).Flash;
        if (flash.Length == 0) return;
        flashStep = Math.Clamp(index, 0, flash.Length - 1);
        flashWait = flash[flashStep].Tics;
        flashOnce = once;
    }

    private bool HasAmmo()
    {
        var def = DoomWeapons.Of(ready);
        return def.Ammo == AmmoKind.None || ammo[(int)def.Ammo] >= def.Cost;
    }

    private void Spend(int count)
    {
        var kind = DoomWeapons.Of(ready).Ammo;
        if (kind == AmmoKind.None) return;
        ammo[(int)kind] = Math.Max(0, ammo[(int)kind] - count);
    }

    private void Add(AmmoKind kind, int amount)
    {
        int max = DoomWeapons.MaxAmmo(kind);
        ammo[(int)kind] = Math.Min(max, ammo[(int)kind] + amount);
    }

    private WeaponId SlotOne()
    {
        if (!owned[(int)WeaponId.Chainsaw]) return WeaponId.Fist;
        return ready == WeaponId.Chainsaw ? WeaponId.Fist : WeaponId.Chainsaw;
    }

    private WeaponId? SlotThree()
    {
        bool shotgun = owned[(int)WeaponId.Shotgun];
        bool super = owned[(int)WeaponId.SuperShotgun];
        if (ready == WeaponId.Shotgun && super) return WeaponId.SuperShotgun;
        if (ready == WeaponId.SuperShotgun && shotgun) return WeaponId.Shotgun;
        if (super) return WeaponId.SuperShotgun;
        if (shotgun) return WeaponId.Shotgun;
        return null;
    }

    private WeaponId Fallback()
    {
        if (owned[(int)WeaponId.Plasma] && ammo[(int)AmmoKind.Cells] > 0) return WeaponId.Plasma;
        if (owned[(int)WeaponId.SuperShotgun] && ammo[(int)AmmoKind.Shells] > 2) return WeaponId.SuperShotgun;
        if (owned[(int)WeaponId.Chaingun] && ammo[(int)AmmoKind.Bullets] > 0) return WeaponId.Chaingun;
        if (owned[(int)WeaponId.Shotgun] && ammo[(int)AmmoKind.Shells] > 0) return WeaponId.Shotgun;
        if (ammo[(int)AmmoKind.Bullets] > 0) return WeaponId.Pistol;
        if (owned[(int)WeaponId.Chainsaw]) return WeaponId.Chainsaw;
        if (owned[(int)WeaponId.Rocket] && ammo[(int)AmmoKind.Rockets] > 0) return WeaponId.Rocket;
        if (owned[(int)WeaponId.Bfg] && ammo[(int)AmmoKind.Cells] >= 40) return WeaponId.Bfg;
        return WeaponId.Fist;
    }
}

namespace Doomrender;

internal enum WeaponId
{
    Fist, Pistol, Shotgun, Chaingun, Rocket, Plasma, Bfg, Chainsaw, SuperShotgun
}

internal enum AmmoKind { None, Bullets, Shells, Rockets, Cells }

internal enum WeaponCue
{
    None, Ready, Lower, Raise, Refire, Punch, Saw, Pistol, Shotgun, Super, Chaingun,
    Flash, Missile, Plasma, Bfg, BfgSound, Open, Load, Close, Reload
}

internal readonly record struct WeaponStep(string Frame, int Tics, WeaponCue Cue);

internal readonly record struct WeaponDef(
    WeaponId Id, int Slot, AmmoKind Ammo, int Cost, bool AutoFire,
    string ReadyA, string ReadyB, int ReadyTics,
    WeaponStep[] Attack, WeaponStep[] Flash);

// Weapon slots, frames, and timings from the Doom II tables.
// Slot 1 is fist and chainsaw. Slot 3 is shotgun and super shotgun.
// Keys 8 and 9 have no weapon in Doom II.
internal static class DoomWeapons
{
    public static readonly WeaponDef[] All =
    [
        new(WeaponId.Fist, 1, AmmoKind.None, 0, true, "PUNGA0", "PUNGA0", 1,
        [
            new("PUNGB0", 4, WeaponCue.None), new("PUNGC0", 4, WeaponCue.Punch),
            new("PUNGD0", 5, WeaponCue.None), new("PUNGC0", 4, WeaponCue.None),
            new("PUNGB0", 5, WeaponCue.Refire)
        ], []),
        new(WeaponId.Pistol, 2, AmmoKind.Bullets, 1, true, "PISGA0", "PISGA0", 1,
        [
            new("PISGA0", 4, WeaponCue.None), new("PISGB0", 6, WeaponCue.Pistol),
            new("PISGC0", 4, WeaponCue.None), new("PISGB0", 5, WeaponCue.Refire)
        ], [new("PISFA0", 7, WeaponCue.None)]),
        new(WeaponId.Shotgun, 3, AmmoKind.Shells, 1, true, "SHTGA0", "SHTGA0", 1,
        [
            new("SHTGA0", 3, WeaponCue.None), new("SHTGA0", 7, WeaponCue.Shotgun),
            new("SHTGB0", 5, WeaponCue.None), new("SHTGC0", 5, WeaponCue.None),
            new("SHTGD0", 4, WeaponCue.None), new("SHTGC0", 5, WeaponCue.None),
            new("SHTGB0", 5, WeaponCue.None), new("SHTGA0", 3, WeaponCue.None),
            new("SHTGA0", 7, WeaponCue.Refire)
        ], [new("SHTFA0", 4, WeaponCue.None), new("SHTFB0", 3, WeaponCue.None)]),
        new(WeaponId.Chaingun, 4, AmmoKind.Bullets, 1, true, "CHGGA0", "CHGGA0", 1,
        [
            new("CHGGA0", 4, WeaponCue.Chaingun), new("CHGGB0", 4, WeaponCue.Chaingun),
            new("CHGGB0", 0, WeaponCue.Refire)
        ], [new("CHGFA0", 5, WeaponCue.None), new("CHGFB0", 5, WeaponCue.None)]),
        new(WeaponId.Rocket, 5, AmmoKind.Rockets, 1, false, "MISGA0", "MISGA0", 1,
        [
            new("MISGB0", 8, WeaponCue.Flash), new("MISGB0", 12, WeaponCue.Missile),
            new("MISGB0", 0, WeaponCue.Refire)
        ],
        [
            new("MISFA0", 3, WeaponCue.None), new("MISFB0", 4, WeaponCue.None),
            new("MISFC0", 4, WeaponCue.None), new("MISFD0", 4, WeaponCue.None)
        ]),
        new(WeaponId.Plasma, 6, AmmoKind.Cells, 1, true, "PLSGA0", "PLSGA0", 1,
        [
            new("PLSGA0", 3, WeaponCue.Plasma), new("PLSGB0", 20, WeaponCue.Refire)
        ], [new("PLSFA0", 4, WeaponCue.None), new("PLSFB0", 4, WeaponCue.None)]),
        new(WeaponId.Bfg, 7, AmmoKind.Cells, 40, false, "BFGGA0", "BFGGA0", 1,
        [
            new("BFGGA0", 20, WeaponCue.BfgSound), new("BFGGB0", 10, WeaponCue.Flash),
            new("BFGGB0", 10, WeaponCue.Bfg), new("BFGGB0", 20, WeaponCue.Refire)
        ], [new("BFGFA0", 11, WeaponCue.None), new("BFGFB0", 6, WeaponCue.None)]),
        new(WeaponId.Chainsaw, 1, AmmoKind.None, 0, true, "SAWGC0", "SAWGD0", 4,
        [
            new("SAWGA0", 4, WeaponCue.Saw), new("SAWGB0", 4, WeaponCue.Saw),
            new("SAWGB0", 0, WeaponCue.Refire)
        ], []),
        new(WeaponId.SuperShotgun, 3, AmmoKind.Shells, 2, true, "SHT2A0", "SHT2A0", 1,
        [
            new("SHT2A0", 3, WeaponCue.None), new("SHT2A0", 7, WeaponCue.Super),
            new("SHT2B0", 7, WeaponCue.None), new("SHT2C0", 7, WeaponCue.Reload),
            new("SHT2D0", 7, WeaponCue.Open), new("SHT2E0", 7, WeaponCue.None),
            new("SHT2F0", 7, WeaponCue.Load), new("SHT2G0", 6, WeaponCue.None),
            new("SHT2H0", 6, WeaponCue.Close), new("SHT2A0", 5, WeaponCue.Refire)
        ], [new("SHT2I0", 5, WeaponCue.None), new("SHT2J0", 4, WeaponCue.None)])
    ];

    public static WeaponDef Of(WeaponId id) => All[(int)id];

    public static WeaponId? Pickup(string? family) => family switch
    {
        "SHOT" => WeaponId.Shotgun,
        "SGN2" => WeaponId.SuperShotgun,
        "MGUN" => WeaponId.Chaingun,
        "LAUN" => WeaponId.Rocket,
        "PLAS" => WeaponId.Plasma,
        "BFUG" => WeaponId.Bfg,
        "CSAW" => WeaponId.Chainsaw,
        _ => null
    };

    public static (AmmoKind Kind, int Clips)? AmmoPickup(string? family) => family switch
    {
        "CLIP" => (AmmoKind.Bullets, 1),
        "AMMO" => (AmmoKind.Bullets, 5),
        "SHEL" => (AmmoKind.Shells, 1),
        "SBOX" => (AmmoKind.Shells, 5),
        "ROCK" => (AmmoKind.Rockets, 1),
        "BROK" => (AmmoKind.Rockets, 5),
        "CELL" => (AmmoKind.Cells, 1),
        "CELP" => (AmmoKind.Cells, 5),
        _ => null
    };

    public static int ClipSize(AmmoKind kind) => kind switch
    {
        AmmoKind.Bullets => 10,
        AmmoKind.Shells => 4,
        AmmoKind.Rockets => 1,
        AmmoKind.Cells => 20,
        _ => 0
    };

    public static int MaxAmmo(AmmoKind kind) => kind switch
    {
        AmmoKind.Bullets => 200,
        AmmoKind.Shells => 50,
        AmmoKind.Rockets => 50,
        AmmoKind.Cells => 300,
        _ => 0
    };

    // Ammo included with a newly picked up weapon, in clips.
    public static int GiftClips(WeaponId id) => id switch
    {
        WeaponId.Shotgun or WeaponId.SuperShotgun => 2,
        WeaponId.Chaingun => 2,
        WeaponId.Rocket => 2,
        WeaponId.Plasma or WeaponId.Bfg => 2,
        _ => 0
    };
}

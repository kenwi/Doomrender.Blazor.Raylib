namespace Doomrender;

internal enum Ranged { None, Hitscan, Ball }

internal readonly record struct ActorStats(
    int Health, int Speed, int Radius, int Height, int Pain,
    string See, string Active, string PainSound, string Death, string AttackSound,
    bool Melee, Ranged Ranged, string? Shot, int ShotSpeed)
{
    public float WorldRadius => Radius * DoomMap.Scale;
    public float WorldHeight => Height * DoomMap.Scale;
    // P_CheckMeleeRange: 64 - 20 + target radius (16 for the player).
    public float MeleeReach => 60f * DoomMap.Scale;
}

internal static class DoomActors
{
    private static readonly Dictionary<string, ActorStats> Stats = new(StringComparer.Ordinal)
    {
        ["POSS"] = new(20, 8, 20, 56, 200, "POSIT1", "POSACT", "POPAIN", "PODTH1", "PISTOL", false, Ranged.Hitscan, null, 0),
        ["SPOS"] = new(30, 8, 20, 56, 170, "POSIT2", "POSACT", "POPAIN", "PODTH2", "SHOTGN", false, Ranged.Hitscan, null, 0),
        ["CPOS"] = new(70, 8, 20, 56, 170, "POSIT2", "POSACT", "POPAIN", "PODTH2", "SHOTGN", false, Ranged.Hitscan, null, 0),
        ["SSWV"] = new(50, 8, 20, 56, 170, "SSSIT", "POSACT", "POPAIN", "SSDTH", "SHOTGN", false, Ranged.Hitscan, null, 0),
        ["TROO"] = new(60, 8, 20, 56, 200, "BGSIT1", "BGACT", "POPAIN", "BGDTH1", "FIRSHT", true, Ranged.Ball, "BAL1", 10),
        ["SARG"] = new(150, 10, 30, 56, 180, "SGTSIT", "DMACT", "DMPAIN", "SGTDTH", "SGTATK", true, Ranged.None, null, 0),
        ["HEAD"] = new(400, 8, 31, 56, 128, "CACSIT", "DMACT", "DMPAIN", "CACDTH", "FIRSHT", true, Ranged.Ball, "BAL2", 10),
        ["SKUL"] = new(100, 8, 16, 56, 256, "", "DMACT", "DMPAIN", "FIRXPL", "SKLATK", false, Ranged.Ball, null, 0),
        ["BOSS"] = new(1000, 8, 24, 64, 50, "BRSSIT", "DMACT", "DMPAIN", "BRSDTH", "FIRSHT", true, Ranged.Ball, "BAL7", 15),
        ["BOS2"] = new(500, 8, 24, 64, 50, "KNTSIT", "DMACT", "DMPAIN", "KNTDTH", "FIRSHT", true, Ranged.Ball, "BAL7", 15),
        ["FATT"] = new(600, 8, 48, 64, 80, "MANSIT", "POSACT", "MNPAIN", "MANDTH", "FIRSHT", false, Ranged.Ball, "MANF", 20),
        ["BSPI"] = new(500, 12, 64, 64, 128, "BSPSIT", "BSPACT", "DMPAIN", "BSPDTH", "PLASMA", false, Ranged.Ball, "APLS", 25),
        ["CYBR"] = new(4000, 16, 40, 110, 20, "CYBSIT", "DMACT", "DMPAIN", "CYBDTH", "RLAUNC", false, Ranged.Ball, "MISL", 20),
        ["SPID"] = new(3000, 12, 128, 100, 40, "SPISIT", "DMACT", "DMPAIN", "SPIDTH", "SHOTGN", false, Ranged.Hitscan, null, 0),
        ["VILE"] = new(700, 15, 20, 56, 10, "VILSIT", "VILACT", "VIPAIN", "VILDTH", "BAREXP", false, Ranged.Hitscan, null, 0),
        ["SKEL"] = new(300, 10, 20, 56, 100, "SKESIT", "SKEACT", "POPAIN", "SKEDTH", "SKEATK", true, Ranged.Ball, "FATB", 10),
        ["PAIN"] = new(400, 8, 31, 56, 128, "PESIT", "DMACT", "PEPAIN", "PEDTH", "SKLATK", false, Ranged.Ball, "SKUL", 20)
    };

    public static bool TryGet(string? family, out ActorStats stats)
    {
        stats = default;
        return !string.IsNullOrEmpty(family) && Stats.TryGetValue(family, out stats);
    }

    // Walk states call the chase code once per state. Zombiemen step every 4 tics
    // (70 units per second). Imps step every 3 tics (93.3 units per second).
    public static int ChaseTics(string? family) => family switch
    {
        "SPOS" or "CPOS" or "SSWV" or "TROO" or "BOSS" or "BOS2" or "HEAD" or
        "BSPI" or "CYBR" or "SPID" or "PAIN" => 3,
        "SARG" or "SKEL" or "VILE" => 2,
        "SKUL" => 6,
        _ => 4
    };

    // Zero-based first damaging action in Attack, counting zero-tic states.
    public static int AttackFrame(string? family) => family switch
    {
        "SSWV" or "TROO" or "SARG" or "HEAD" or "BOSS" or "BOS2" or "SKEL" => 2,
        "PAIN" => 3,
        "VILE" => 9,
        _ => 1
    };

    public static string SeeSound(string? family) => family switch
    {
        "POSS" or "SPOS" or "CPOS" => Pick("POSIT1", "POSIT2", "POSIT3"),
        "TROO" => Pick("BGSIT1", "BGSIT2"),
        _ => TryGet(family, out var stats) ? stats.See : ""
    };

    public static string DeathSound(string? family) => family switch
    {
        "POSS" or "SPOS" or "CPOS" => Pick("PODTH1", "PODTH2", "PODTH3"),
        "TROO" => Pick("BGDTH1", "BGDTH2"),
        _ => TryGet(family, out var stats) ? stats.Death : ""
    };

    public static bool Classic(string? family) => family is "POSS" or "SPOS" or "CPOS" or "SSWV" or "TROO";

    // A_Chase enters the melee state only when info.meleestate is set.
    // Cacodemons and lost souls bite or charge from their missile state.
    public static bool MeleeState(string? family) => family is "TROO" or "SARG" or "BOSS" or "BOS2" or "SKEL";

    public static bool Floats(string? family) => family is "HEAD" or "PAIN" or "SKUL";

    private static string Pick(params string[] names) => names[Random.Shared.Next(names.Length)];
}

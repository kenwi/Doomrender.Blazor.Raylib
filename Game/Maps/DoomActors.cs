namespace Doomrender;

internal enum Ranged { None, Hitscan, Ball }

internal readonly record struct ActorStats(
    int Health, int Speed, int Radius, int Height, int Pain,
    string See, string Active, string PainSound, string Death, string AttackSound,
    bool Melee, Ranged Ranged, string? Shot, int ShotSpeed)
{
    public float WorldRadius => Radius * DoomMap.Scale;
    public float WorldHeight => Height * DoomMap.Scale;
    public float MeleeReach => WorldRadius + 0.3f + 64f * DoomMap.Scale;
}

internal static class DoomActors
{
    private static readonly Dictionary<string, ActorStats> Stats = new(StringComparer.Ordinal)
    {
        ["POSS"] = new(20, 8, 20, 56, 200, "POSIT1", "POSACT", "POPAIN", "PODTH1", "PISTOL", false, Ranged.Hitscan, null, 0),
        ["SPOS"] = new(30, 8, 20, 56, 170, "POSIT2", "POSACT", "POPAIN", "PODTH2", "SHOTGN", false, Ranged.Hitscan, null, 0),
        ["CPOS"] = new(70, 8, 20, 56, 170, "POSIT2", "POSACT", "POPAIN", "PODTH2", "PISTOL", false, Ranged.Hitscan, null, 0),
        ["SSWV"] = new(50, 8, 20, 56, 170, "POSIT2", "POSACT", "POPAIN", "PODTH2", "PISTOL", false, Ranged.Hitscan, null, 0),
        ["TROO"] = new(60, 8, 20, 56, 200, "BGSIT1", "BGACT", "POPAIN", "BGDTH1", "FIRSHT", true, Ranged.Ball, "BAL1", 10),
        ["SARG"] = new(150, 10, 30, 56, 180, "SGTSIT", "DMACT", "DMPAIN", "SGTDTH", "SGTATK", true, Ranged.None, null, 0),
        ["HEAD"] = new(400, 8, 31, 56, 128, "CACSIT", "DMACT", "DMPAIN", "CACDTH", "FIRSHT", true, Ranged.Ball, "BAL2", 10),
        ["SKUL"] = new(100, 8, 16, 56, 256, "SKLATK", "DMACT", "DMPAIN", "SKLDTH", "SKLATK", true, Ranged.None, null, 0),
        ["BOSS"] = new(1000, 8, 24, 64, 50, "BRSSIT", "DMACT", "DMPAIN", "BRSDTH", "FIRSHT", true, Ranged.Ball, "BAL7", 15),
        ["BOS2"] = new(500, 8, 24, 64, 50, "KNTSIT", "DMACT", "DMPAIN", "KNTDTH", "FIRSHT", true, Ranged.Ball, "BAL7", 15),
        ["FATT"] = new(600, 8, 48, 64, 80, "MANSIT", "POSACT", "MNPAIN", "MANDTH", "FIRSHT", false, Ranged.Ball, "MANF", 20),
        ["BSPI"] = new(500, 12, 64, 64, 40, "BSPSIT", "BSPACT", "DMPAIN", "BSPDTH", "PLASMA", false, Ranged.Ball, "APLS", 25),
        ["CYBR"] = new(4000, 16, 40, 110, 20, "CYBSIT", "DMACT", "DMPAIN", "CYBDTH", "RLAUNC", false, Ranged.Ball, "MISL", 20),
        ["SPID"] = new(3000, 12, 128, 100, 40, "SPISIT", "DMACT", "DMPAIN", "SPIDTH", "SHOTGN", false, Ranged.Hitscan, null, 0),
        ["VILE"] = new(700, 15, 20, 56, 10, "VILSIT", "VILACT", "VIPAIN", "VILDTH", "FLAMST", false, Ranged.Hitscan, null, 0),
        ["SKEL"] = new(300, 8, 20, 56, 100, "SKESIT", "SKEACT", "POPAIN", "SKEDTH", "SKEATK", true, Ranged.Ball, "FATB", 10),
        ["PAIN"] = new(400, 8, 31, 56, 128, "PESIT", "DMACT", "PEPAIN", "PEDTH", "SKLATK", false, Ranged.Hitscan, null, 0)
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
        "TROO" or "BOSS" or "BOS2" or "HEAD" or "SKUL" => 3,
        "SARG" => 2,
        _ => 4
    };

    public static int AttackFrame(string? family) => family == "TROO" ? 2 : 1;

    public static string SeeSound(string? family) => family switch
    {
        "POSS" => Pick("POSIT1", "POSIT2", "POSIT3"),
        "TROO" => Pick("BGSIT1", "BGSIT2"),
        _ => ""
    };

    public static string DeathSound(string? family) => family switch
    {
        "POSS" => Pick("PODTH1", "PODTH2", "PODTH3"),
        "TROO" => Pick("BGDTH1", "BGDTH2"),
        _ => ""
    };

    public static bool Classic(string? family) => family is "POSS" or "TROO";

    private static string Pick(params string[] names) => names[Random.Shared.Next(names.Length)];
}

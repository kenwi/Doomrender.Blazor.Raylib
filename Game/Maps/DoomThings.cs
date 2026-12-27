namespace Doomrender;

internal static class DoomThings
{
    // Doom II doomednums to the idle sprite prefix used by the IWAD.
    private static readonly Dictionary<int, string> Sprites = new()
    {
        [5] = "BKEY", [6] = "YKEY", [13] = "RKEY",
        [38] = "RSKU", [39] = "YSKU", [40] = "BSKU",
        [7] = "SPID", [9] = "SPOS", [16] = "CYBR", [58] = "SARG",
        [64] = "VILE", [65] = "CPOS", [66] = "SKEL", [67] = "FATT",
        [68] = "BSPI", [69] = "BOS2", [71] = "PAIN", [84] = "SSWV",
        [88] = "BBRN", [89] = "BBRN",
        [3001] = "TROO", [3002] = "SARG", [3003] = "BOSS",
        [3004] = "POSS", [3005] = "HEAD", [3006] = "SKUL",
        [2001] = "SHOT", [2002] = "MGUN", [2003] = "LAUN",
        [2004] = "PLAS", [2005] = "CSAW", [2006] = "BFUG",
        [2007] = "CLIP", [2008] = "SHEL", [2010] = "ROCK",
        [2046] = "BROK", [2047] = "CELL", [2048] = "AMMO",
        [2049] = "SBOX", [17] = "CELP", [8] = "BPAK",
        [2011] = "STIM", [2012] = "MEDI", [2013] = "SOUL",
        [2014] = "BON1", [2015] = "BON2", [2018] = "ARM1",
        [2019] = "ARM2", [2022] = "PINV", [2023] = "PSTR",
        [2024] = "PINS", [2025] = "SUIT", [2026] = "PMAP",
        [2045] = "PVIS", [83] = "MEGA",
        [2035] = "BAR1", [70] = "FCAN",
        [34] = "CAND", [35] = "CBRA", [44] = "TBLU", [45] = "TGRN",
        [46] = "TRED", [47] = "SMIT", [48] = "ELEC",
        [2028] = "COLU", [30] = "COL1", [31] = "COL2", [32] = "COL3",
        [33] = "COL4", [37] = "COL6", [36] = "COL5",
        [41] = "CEYE", [42] = "FSKU", [43] = "TRE1",
        [54] = "TRE2", [29] = "POL3", [55] = "POL1", [56] = "POL4",
        [57] = "POL2", [25] = "POL6", [26] = "POL6", [27] = "POL6", [28] = "POL6",
        [24] = "POL5", [49] = "GOR1", [50] = "GOR2", [51] = "GOR3",
        [52] = "GOR4", [53] = "GOR5", [59] = "GOR2", [60] = "GOR4",
        [61] = "GOR3", [62] = "GOR5", [63] = "GOR1",
        [73] = "HDB1", [74] = "HDB2", [75] = "HDB3", [76] = "HDB4",
        [77] = "HDB5", [78] = "HDB6", [79] = "POB1", [80] = "POB2",
        [81] = "BRS1", [82] = "SGN2", [85] = "TLMP", [86] = "TLP2"
    };

    public static string? Sprite(int type) => Sprites.GetValueOrDefault(type);
}

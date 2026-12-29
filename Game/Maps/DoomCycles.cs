namespace Doomrender;

public readonly record struct DoomCycle(string Name, bool Loop, (string Frame, int Tics)[] Steps);

public static class DoomCycles
{
    // Attack covers one sequence. Doom's conditional refire jumps past the
    // wind-up, so looping the entire cycle would replay it and never exit.
    private static readonly Dictionary<string, DoomCycle[]> Cycles = new(StringComparer.Ordinal)
    {
        ["AMMO"] =
        [
            new("Idle", false, [("AMMOA", -1)]),
        ],
        ["ARM1"] =
        [
            new("Idle", false, [("ARM1A", 6)]),
        ],
        ["ARM2"] =
        [
            new("Idle", false, [("ARM2A", 6)]),
        ],
        ["BAR1"] =
        [
            new("Idle", true, [("BAR1A", 6), ("BAR1B", 6)]),
            new("Death", false, [("BEXPA", 5), ("BEXPB", 5), ("BEXPC", 5), ("BEXPD", 10), ("BEXPE", 10)]),
        ],
        ["BBRN"] =
        [
            new("Stand", false, [("BBRNA", -1)]),
            new("Pain", false, [("BBRNB", 36)]),
            new("Death", false, [("BBRNA", 100), ("BBRNA", 10), ("BBRNA", 10), ("BBRNA", -1)]),
        ],
        ["BFUG"] =
        [
            new("Idle", false, [("BFUGA", -1)]),
        ],
        ["BKEY"] =
        [
            new("Idle", true, [("BKEYA", 10), ("BKEYB", 10)]),
        ],
        ["BON1"] =
        [
            new("Idle", false, [("BON1A", 6)]),
        ],
        ["BON2"] =
        [
            new("Idle", false, [("BON2A", 6)]),
        ],
        ["BOS2"] =
        [
            new("Stand", true, [("BOS2A", 10), ("BOS2B", 10)]),
            new("Walk", true, [("BOS2A", 3), ("BOS2A", 3), ("BOS2B", 3), ("BOS2B", 3), ("BOS2C", 3), ("BOS2C", 3), ("BOS2D", 3), ("BOS2D", 3)]),
            new("Attack", false, [("BOS2E", 8), ("BOS2F", 8), ("BOS2G", 8)]),
            new("Pain", false, [("BOS2H", 2), ("BOS2H", 2)]),
            new("Death", false, [("BOS2I", 8), ("BOS2J", 8), ("BOS2K", 8), ("BOS2L", 8), ("BOS2M", 8), ("BOS2N", 8), ("BOS2O", -1)]),
            new("Raise", false, [("BOS2O", 8), ("BOS2N", 8), ("BOS2M", 8), ("BOS2L", 8), ("BOS2K", 8), ("BOS2J", 8), ("BOS2I", 8)]),
        ],
        ["BOSS"] =
        [
            new("Stand", true, [("BOSSA", 10), ("BOSSB", 10)]),
            new("Walk", true, [("BOSSA", 3), ("BOSSA", 3), ("BOSSB", 3), ("BOSSB", 3), ("BOSSC", 3), ("BOSSC", 3), ("BOSSD", 3), ("BOSSD", 3)]),
            new("Attack", false, [("BOSSE", 8), ("BOSSF", 8), ("BOSSG", 8)]),
            new("Pain", false, [("BOSSH", 2), ("BOSSH", 2)]),
            new("Death", false, [("BOSSI", 8), ("BOSSJ", 8), ("BOSSK", 8), ("BOSSL", 8), ("BOSSM", 8), ("BOSSN", 8), ("BOSSO", -1)]),
            new("Raise", false, [("BOSSO", 8), ("BOSSN", 8), ("BOSSM", 8), ("BOSSL", 8), ("BOSSK", 8), ("BOSSJ", 8), ("BOSSI", 8)]),
        ],
        ["BPAK"] =
        [
            new("Idle", false, [("BPAKA", -1)]),
        ],
        ["BROK"] =
        [
            new("Idle", false, [("BROKA", -1)]),
        ],
        ["BRS1"] =
        [
            new("Idle", false, [("BRS1A", -1)]),
        ],
        ["BSKU"] =
        [
            new("Idle", true, [("BSKUA", 10), ("BSKUB", 10)]),
        ],
        ["BSPI"] =
        [
            new("Stand", true, [("BSPIA", 10), ("BSPIB", 10)]),
            new("Walk", true, [("BSPIA", 3), ("BSPIA", 3), ("BSPIB", 3), ("BSPIB", 3), ("BSPIC", 3), ("BSPIC", 3), ("BSPID", 3), ("BSPID", 3), ("BSPIE", 3), ("BSPIE", 3), ("BSPIF", 3), ("BSPIF", 3)]),
            new("Sight", false, [("BSPIA", 20)]),
            new("Attack", false, [("BSPIA", 20), ("BSPIG", 4), ("BSPIH", 4), ("BSPIH", 1)]),
            new("Pain", false, [("BSPII", 3), ("BSPII", 3)]),
            new("Death", false, [("BSPIJ", 20), ("BSPIK", 7), ("BSPIL", 7), ("BSPIM", 7), ("BSPIN", 7), ("BSPIO", 7), ("BSPIP", -1)]),
            new("Raise", false, [("BSPIP", 5), ("BSPIO", 5), ("BSPIN", 5), ("BSPIM", 5), ("BSPIL", 5), ("BSPIK", 5), ("BSPIJ", 5)]),
        ],
        ["CAND"] =
        [
            new("Idle", false, [("CANDA", -1)]),
        ],
        ["CBRA"] =
        [
            new("Idle", false, [("CBRAA", -1)]),
        ],
        ["CELL"] =
        [
            new("Idle", false, [("CELLA", -1)]),
        ],
        ["CELP"] =
        [
            new("Idle", false, [("CELPA", -1)]),
        ],
        ["CEYE"] =
        [
            new("Idle", true, [("CEYEA", 6), ("CEYEB", 6), ("CEYEC", 6), ("CEYEB", 6)]),
        ],
        ["CLIP"] =
        [
            new("Idle", false, [("CLIPA", -1)]),
        ],
        ["COL1"] =
        [
            new("Idle", false, [("COL1A", -1)]),
        ],
        ["COL2"] =
        [
            new("Idle", false, [("COL2A", -1)]),
        ],
        ["COL3"] =
        [
            new("Idle", false, [("COL3A", -1)]),
        ],
        ["COL4"] =
        [
            new("Idle", false, [("COL4A", -1)]),
        ],
        ["COL5"] =
        [
            new("Idle", true, [("COL5A", 14), ("COL5B", 14)]),
        ],
        ["COL6"] =
        [
            new("Idle", false, [("COL6A", -1)]),
        ],
        ["COLU"] =
        [
            new("Idle", false, [("COLUA", -1)]),
        ],
        ["CPOS"] =
        [
            new("Stand", true, [("CPOSA", 10), ("CPOSB", 10)]),
            new("Walk", true, [("CPOSA", 3), ("CPOSA", 3), ("CPOSB", 3), ("CPOSB", 3), ("CPOSC", 3), ("CPOSC", 3), ("CPOSD", 3), ("CPOSD", 3)]),
            new("Attack", false, [("CPOSE", 10), ("CPOSF", 4), ("CPOSE", 4), ("CPOSF", 1)]),
            new("Pain", false, [("CPOSG", 3), ("CPOSG", 3)]),
            new("Death", false, [("CPOSH", 5), ("CPOSI", 5), ("CPOSJ", 5), ("CPOSK", 5), ("CPOSL", 5), ("CPOSM", 5), ("CPOSN", -1)]),
            new("Gib", false, [("CPOSO", 5), ("CPOSP", 5), ("CPOSQ", 5), ("CPOSR", 5), ("CPOSS", 5), ("CPOST", -1)]),
            new("Raise", false, [("CPOSN", 5), ("CPOSM", 5), ("CPOSL", 5), ("CPOSK", 5), ("CPOSJ", 5), ("CPOSI", 5), ("CPOSH", 5)]),
        ],
        ["CSAW"] =
        [
            new("Idle", false, [("CSAWA", -1)]),
        ],
        ["CYBR"] =
        [
            new("Stand", true, [("CYBRA", 10), ("CYBRB", 10)]),
            new("Walk", true, [("CYBRA", 3), ("CYBRA", 3), ("CYBRB", 3), ("CYBRB", 3), ("CYBRC", 3), ("CYBRC", 3), ("CYBRD", 3), ("CYBRD", 3)]),
            new("Attack", false, [("CYBRE", 6), ("CYBRF", 12), ("CYBRE", 12), ("CYBRF", 12), ("CYBRE", 12), ("CYBRF", 12)]),
            new("Pain", false, [("CYBRG", 10)]),
            new("Death", false, [("CYBRH", 10), ("CYBRI", 10), ("CYBRJ", 10), ("CYBRK", 10), ("CYBRL", 10), ("CYBRM", 10), ("CYBRN", 10), ("CYBRO", 10), ("CYBRP", 30), ("CYBRP", -1)]),
        ],
        ["ELEC"] =
        [
            new("Idle", false, [("ELECA", -1)]),
        ],
        ["FATT"] =
        [
            new("Stand", true, [("FATTA", 15), ("FATTB", 15)]),
            new("Walk", true, [("FATTA", 4), ("FATTA", 4), ("FATTB", 4), ("FATTB", 4), ("FATTC", 4), ("FATTC", 4), ("FATTD", 4), ("FATTD", 4), ("FATTE", 4), ("FATTE", 4), ("FATTF", 4), ("FATTF", 4)]),
            new("Attack", false, [("FATTG", 20), ("FATTH", 10), ("FATTI", 5), ("FATTG", 5), ("FATTH", 10), ("FATTI", 5), ("FATTG", 5), ("FATTH", 10), ("FATTI", 5), ("FATTG", 5)]),
            new("Pain", false, [("FATTJ", 3), ("FATTJ", 3)]),
            new("Death", false, [("FATTK", 6), ("FATTL", 6), ("FATTM", 6), ("FATTN", 6), ("FATTO", 6), ("FATTP", 6), ("FATTQ", 6), ("FATTR", 6), ("FATTS", 6), ("FATTT", -1)]),
            new("Raise", false, [("FATTR", 5), ("FATTQ", 5), ("FATTP", 5), ("FATTO", 5), ("FATTN", 5), ("FATTM", 5), ("FATTL", 5), ("FATTK", 5)]),
        ],
        ["FCAN"] =
        [
            new("Idle", true, [("FCANA", 4), ("FCANB", 4), ("FCANC", 4)]),
        ],
        ["FSKU"] =
        [
            new("Idle", true, [("FSKUA", 6), ("FSKUB", 6), ("FSKUC", 6)]),
        ],
        ["GOR1"] =
        [
            new("Idle", true, [("GOR1A", 10), ("GOR1B", 15), ("GOR1C", 8), ("GOR1B", 6)]),
        ],
        ["GOR2"] =
        [
            new("Idle", false, [("GOR2A", -1)]),
        ],
        ["GOR3"] =
        [
            new("Idle", false, [("GOR3A", -1)]),
        ],
        ["GOR4"] =
        [
            new("Idle", false, [("GOR4A", -1)]),
        ],
        ["GOR5"] =
        [
            new("Idle", false, [("GOR5A", -1)]),
        ],
        ["HDB1"] =
        [
            new("Idle", false, [("HDB1A", -1)]),
        ],
        ["HDB2"] =
        [
            new("Idle", false, [("HDB2A", -1)]),
        ],
        ["HDB3"] =
        [
            new("Idle", false, [("HDB3A", -1)]),
        ],
        ["HDB4"] =
        [
            new("Idle", false, [("HDB4A", -1)]),
        ],
        ["HDB5"] =
        [
            new("Idle", false, [("HDB5A", -1)]),
        ],
        ["HDB6"] =
        [
            new("Idle", false, [("HDB6A", -1)]),
        ],
        ["HEAD"] =
        [
            new("Stand", true, [("HEADA", 10)]),
            new("Walk", true, [("HEADA", 3)]),
            new("Attack", false, [("HEADB", 5), ("HEADC", 5), ("HEADD", 5)]),
            new("Pain", false, [("HEADE", 3), ("HEADE", 3), ("HEADF", 6)]),
            new("Death", false, [("HEADG", 8), ("HEADH", 8), ("HEADI", 8), ("HEADJ", 8), ("HEADK", 8), ("HEADL", -1)]),
            new("Raise", false, [("HEADL", 8), ("HEADK", 8), ("HEADJ", 8), ("HEADI", 8), ("HEADH", 8), ("HEADG", 8)]),
        ],
        ["LAUN"] =
        [
            new("Idle", false, [("LAUNA", -1)]),
        ],
        ["MEDI"] =
        [
            new("Idle", false, [("MEDIA", -1)]),
        ],
        ["MEGA"] =
        [
            new("Idle", true, [("MEGAA", 6), ("MEGAB", 6), ("MEGAC", 6), ("MEGAD", 6)]),
        ],
        ["MGUN"] =
        [
            new("Idle", false, [("MGUNA", -1)]),
        ],
        ["PAIN"] =
        [
            new("Stand", true, [("PAINA", 10)]),
            new("Walk", true, [("PAINA", 3), ("PAINA", 3), ("PAINB", 3), ("PAINB", 3), ("PAINC", 3), ("PAINC", 3)]),
            new("Attack", false, [("PAIND", 5), ("PAINE", 5), ("PAINF", 5), ("PAINF", 0)]),
            new("Pain", false, [("PAING", 6), ("PAING", 6)]),
            new("Death", false, [("PAINH", 8), ("PAINI", 8), ("PAINJ", 8), ("PAINK", 8), ("PAINL", 8), ("PAINM", 8)]),
            new("Raise", false, [("PAINM", 8), ("PAINL", 8), ("PAINK", 8), ("PAINJ", 8), ("PAINI", 8), ("PAINH", 8)]),
        ],
        ["PINS"] =
        [
            new("Idle", true, [("PINSA", 6), ("PINSB", 6), ("PINSC", 6), ("PINSD", 6)]),
        ],
        ["PINV"] =
        [
            new("Idle", true, [("PINVA", 6), ("PINVB", 6), ("PINVC", 6), ("PINVD", 6)]),
        ],
        ["PLAS"] =
        [
            new("Idle", false, [("PLASA", -1)]),
        ],
        ["PMAP"] =
        [
            new("Idle", true, [("PMAPA", 6), ("PMAPB", 6), ("PMAPC", 6), ("PMAPD", 6), ("PMAPC", 6), ("PMAPB", 6)]),
        ],
        ["POB1"] =
        [
            new("Idle", false, [("POB1A", -1)]),
        ],
        ["POB2"] =
        [
            new("Idle", false, [("POB2A", -1)]),
        ],
        ["POL1"] =
        [
            new("Idle", false, [("POL1A", -1)]),
        ],
        ["POL2"] =
        [
            new("Idle", false, [("POL2A", -1)]),
        ],
        ["POL3"] =
        [
            new("Idle", true, [("POL3A", 6), ("POL3B", 6)]),
        ],
        ["POL4"] =
        [
            new("Idle", false, [("POL4A", -1)]),
        ],
        ["POL5"] =
        [
            new("Idle", false, [("POL5A", -1)]),
        ],
        ["POL6"] =
        [
            new("Idle", true, [("POL6A", 6), ("POL6B", 8)]),
        ],
        ["POSS"] =
        [
            new("Stand", true, [("POSSA", 10), ("POSSB", 10)]),
            new("Walk", true, [("POSSA", 4), ("POSSA", 4), ("POSSB", 4), ("POSSB", 4), ("POSSC", 4), ("POSSC", 4), ("POSSD", 4), ("POSSD", 4)]),
            new("Attack", false, [("POSSE", 10), ("POSSF", 8), ("POSSE", 8)]),
            new("Pain", false, [("POSSG", 3), ("POSSG", 3)]),
            new("Death", false, [("POSSH", 5), ("POSSI", 5), ("POSSJ", 5), ("POSSK", 5), ("POSSL", -1)]),
            new("Gib", false, [("POSSM", 5), ("POSSN", 5), ("POSSO", 5), ("POSSP", 5), ("POSSQ", 5), ("POSSR", 5), ("POSSS", 5), ("POSST", 5), ("POSSU", -1)]),
            new("Raise", false, [("POSSK", 5), ("POSSJ", 5), ("POSSI", 5), ("POSSH", 5)]),
        ],
        ["PSTR"] =
        [
            new("Idle", false, [("PSTRA", -1)]),
        ],
        ["PVIS"] =
        [
            new("Idle", true, [("PVISA", 6), ("PVISB", 6)]),
        ],
        ["RKEY"] =
        [
            new("Idle", true, [("RKEYA", 10), ("RKEYB", 10)]),
        ],
        ["ROCK"] =
        [
            new("Idle", false, [("ROCKA", -1)]),
        ],
        ["RSKU"] =
        [
            new("Idle", true, [("RSKUA", 10), ("RSKUB", 10)]),
        ],
        ["SARG"] =
        [
            new("Stand", true, [("SARGA", 10), ("SARGB", 10)]),
            new("Walk", true, [("SARGA", 2), ("SARGA", 2), ("SARGB", 2), ("SARGB", 2), ("SARGC", 2), ("SARGC", 2), ("SARGD", 2), ("SARGD", 2)]),
            new("Attack", false, [("SARGE", 8), ("SARGF", 8), ("SARGG", 8)]),
            new("Pain", false, [("SARGH", 2), ("SARGH", 2)]),
            new("Death", false, [("SARGI", 8), ("SARGJ", 8), ("SARGK", 4), ("SARGL", 4), ("SARGM", 4), ("SARGN", -1)]),
            new("Raise", false, [("SARGN", 5), ("SARGM", 5), ("SARGL", 5), ("SARGK", 5), ("SARGJ", 5), ("SARGI", 5)]),
        ],
        ["SBOX"] =
        [
            new("Idle", false, [("SBOXA", -1)]),
        ],
        ["SGN2"] =
        [
            new("Idle", false, [("SGN2A", -1)]),
        ],
        ["SHEL"] =
        [
            new("Idle", false, [("SHELA", -1)]),
        ],
        ["SHOT"] =
        [
            new("Idle", false, [("SHOTA", -1)]),
        ],
        ["SKEL"] =
        [
            new("Stand", true, [("SKELA", 10), ("SKELB", 10)]),
            new("Walk", true, [("SKELA", 2), ("SKELA", 2), ("SKELB", 2), ("SKELB", 2), ("SKELC", 2), ("SKELC", 2), ("SKELD", 2), ("SKELD", 2), ("SKELE", 2), ("SKELE", 2), ("SKELF", 2), ("SKELF", 2)]),
            new("Attack", false, [("SKELJ", 0), ("SKELJ", 10), ("SKELK", 10), ("SKELK", 10)]),
            new("Melee", false, [("SKELG", 0), ("SKELG", 6), ("SKELH", 6), ("SKELI", 6)]),
            new("Pain", false, [("SKELL", 5), ("SKELL", 5)]),
            new("Death", false, [("SKELL", 7), ("SKELM", 7), ("SKELN", 7), ("SKELO", 7), ("SKELP", 7), ("SKELQ", -1)]),
            new("Raise", false, [("SKELQ", 5), ("SKELP", 5), ("SKELO", 5), ("SKELN", 5), ("SKELM", 5), ("SKELL", 5)]),
        ],
        ["SKUL"] =
        [
            new("Stand", true, [("SKULA", 10), ("SKULB", 10)]),
            new("Walk", true, [("SKULA", 6), ("SKULB", 6)]),
            new("Attack", false, [("SKULC", 10), ("SKULD", 4), ("SKULC", 4), ("SKULD", 4)]),
            new("Pain", false, [("SKULE", 3), ("SKULE", 3)]),
            new("Death", false, [("SKULF", 6), ("SKULG", 6), ("SKULH", 6), ("SKULI", 6), ("SKULJ", 6), ("SKULK", 6)]),
        ],
        ["SMBT"] =
        [
            new("Idle", true, [("SMBTA", 4), ("SMBTB", 4), ("SMBTC", 4), ("SMBTD", 4)]),
        ],
        ["SMGT"] =
        [
            new("Idle", true, [("SMGTA", 4), ("SMGTB", 4), ("SMGTC", 4), ("SMGTD", 4)]),
        ],
        ["SMIT"] =
        [
            new("Idle", false, [("SMITA", -1)]),
        ],
        ["SMRT"] =
        [
            new("Idle", true, [("SMRTA", 4), ("SMRTB", 4), ("SMRTC", 4), ("SMRTD", 4)]),
        ],
        ["SOUL"] =
        [
            new("Idle", true, [("SOULA", 6), ("SOULB", 6), ("SOULC", 6), ("SOULD", 6), ("SOULC", 6), ("SOULB", 6)]),
        ],
        ["SPID"] =
        [
            new("Stand", true, [("SPIDA", 10), ("SPIDB", 10)]),
            new("Walk", true, [("SPIDA", 3), ("SPIDA", 3), ("SPIDB", 3), ("SPIDB", 3), ("SPIDC", 3), ("SPIDC", 3), ("SPIDD", 3), ("SPIDD", 3), ("SPIDE", 3), ("SPIDE", 3), ("SPIDF", 3), ("SPIDF", 3)]),
            new("Attack", false, [("SPIDA", 20), ("SPIDG", 4), ("SPIDH", 4), ("SPIDH", 1)]),
            new("Pain", false, [("SPIDI", 3), ("SPIDI", 3)]),
            new("Death", false, [("SPIDJ", 20), ("SPIDK", 10), ("SPIDL", 10), ("SPIDM", 10), ("SPIDN", 10), ("SPIDO", 10), ("SPIDP", 10), ("SPIDQ", 10), ("SPIDR", 10), ("SPIDS", 30), ("SPIDS", -1)]),
        ],
        ["SPOS"] =
        [
            new("Stand", true, [("SPOSA", 10), ("SPOSB", 10)]),
            new("Walk", true, [("SPOSA", 3), ("SPOSA", 3), ("SPOSB", 3), ("SPOSB", 3), ("SPOSC", 3), ("SPOSC", 3), ("SPOSD", 3), ("SPOSD", 3)]),
            new("Attack", false, [("SPOSE", 10), ("SPOSF", 10), ("SPOSE", 10)]),
            new("Pain", false, [("SPOSG", 3), ("SPOSG", 3)]),
            new("Death", false, [("SPOSH", 5), ("SPOSI", 5), ("SPOSJ", 5), ("SPOSK", 5), ("SPOSL", -1)]),
            new("Gib", false, [("SPOSM", 5), ("SPOSN", 5), ("SPOSO", 5), ("SPOSP", 5), ("SPOSQ", 5), ("SPOSR", 5), ("SPOSS", 5), ("SPOST", 5), ("SPOSU", -1)]),
            new("Raise", false, [("SPOSL", 5), ("SPOSK", 5), ("SPOSJ", 5), ("SPOSI", 5), ("SPOSH", 5)]),
        ],
        ["SSWV"] =
        [
            new("Stand", true, [("SSWVA", 10), ("SSWVB", 10)]),
            new("Walk", true, [("SSWVA", 3), ("SSWVA", 3), ("SSWVB", 3), ("SSWVB", 3), ("SSWVC", 3), ("SSWVC", 3), ("SSWVD", 3), ("SSWVD", 3)]),
            new("Attack", false, [("SSWVE", 10), ("SSWVF", 10), ("SSWVG", 4), ("SSWVF", 6), ("SSWVG", 4), ("SSWVF", 1)]),
            new("Pain", false, [("SSWVH", 3), ("SSWVH", 3)]),
            new("Death", false, [("SSWVI", 5), ("SSWVJ", 5), ("SSWVK", 5), ("SSWVL", 5), ("SSWVM", -1)]),
            new("Gib", false, [("SSWVN", 5), ("SSWVO", 5), ("SSWVP", 5), ("SSWVQ", 5), ("SSWVR", 5), ("SSWVS", 5), ("SSWVT", 5), ("SSWVU", 5), ("SSWVV", -1)]),
            new("Raise", false, [("SSWVM", 5), ("SSWVL", 5), ("SSWVK", 5), ("SSWVJ", 5), ("SSWVI", 5)]),
        ],
        ["STIM"] =
        [
            new("Idle", false, [("STIMA", -1)]),
        ],
        ["SUIT"] =
        [
            new("Idle", false, [("SUITA", -1)]),
        ],
        ["TBLU"] =
        [
            new("Idle", true, [("TBLUA", 4), ("TBLUB", 4), ("TBLUC", 4), ("TBLUD", 4)]),
        ],
        ["TGRN"] =
        [
            new("Idle", true, [("TGRNA", 4), ("TGRNB", 4), ("TGRNC", 4), ("TGRND", 4)]),
        ],
        ["TLMP"] =
        [
            new("Idle", true, [("TLMPA", 4), ("TLMPB", 4), ("TLMPC", 4), ("TLMPD", 4)]),
        ],
        ["TLP2"] =
        [
            new("Idle", true, [("TLP2A", 4), ("TLP2B", 4), ("TLP2C", 4), ("TLP2D", 4)]),
        ],
        ["TRE1"] =
        [
            new("Idle", false, [("TRE1A", -1)]),
        ],
        ["TRE2"] =
        [
            new("Idle", false, [("TRE2A", -1)]),
        ],
        ["TRED"] =
        [
            new("Idle", true, [("TREDA", 4), ("TREDB", 4), ("TREDC", 4), ("TREDD", 4)]),
        ],
        ["TROO"] =
        [
            new("Stand", true, [("TROOA", 10), ("TROOB", 10)]),
            new("Walk", true, [("TROOA", 3), ("TROOA", 3), ("TROOB", 3), ("TROOB", 3), ("TROOC", 3), ("TROOC", 3), ("TROOD", 3), ("TROOD", 3)]),
            new("Attack", false, [("TROOE", 8), ("TROOF", 8), ("TROOG", 6)]),
            new("Pain", false, [("TROOH", 2), ("TROOH", 2)]),
            new("Death", false, [("TROOI", 8), ("TROOJ", 8), ("TROOK", 6), ("TROOL", 6), ("TROOM", -1)]),
            new("Gib", false, [("TROON", 5), ("TROOO", 5), ("TROOP", 5), ("TROOQ", 5), ("TROOR", 5), ("TROOS", 5), ("TROOT", 5), ("TROOU", -1)]),
            new("Raise", false, [("TROOM", 8), ("TROOL", 8), ("TROOK", 6), ("TROOJ", 6), ("TROOI", 6)]),
        ],
        ["VILE"] =
        [
            new("Stand", true, [("VILEA", 10), ("VILEB", 10)]),
            new("Walk", true, [("VILEA", 2), ("VILEA", 2), ("VILEB", 2), ("VILEB", 2), ("VILEC", 2), ("VILEC", 2), ("VILED", 2), ("VILED", 2), ("VILEE", 2), ("VILEE", 2), ("VILEF", 2), ("VILEF", 2)]),
            new("Attack", false, [("VILEG", 0), ("VILEG", 10), ("VILEH", 8), ("VILEI", 8), ("VILEJ", 8), ("VILEK", 8), ("VILEL", 8), ("VILEM", 8), ("VILEN", 8), ("VILEO", 8), ("VILEP", 20)]),
            new("Heal", false, [("VILE[", 10), ("VILE\\", 10), ("VILE]", 10)]),
            new("Pain", false, [("VILEQ", 5), ("VILEQ", 5)]),
            new("Death", false, [("VILEQ", 7), ("VILER", 7), ("VILES", 7), ("VILET", 7), ("VILEU", 7), ("VILEV", 7), ("VILEW", 7), ("VILEX", 5), ("VILEY", 5), ("VILEZ", -1)]),
        ],
        ["YKEY"] =
        [
            new("Idle", true, [("YKEYA", 10), ("YKEYB", 10)]),
        ],
        ["YSKU"] =
        [
            new("Idle", true, [("YSKUA", 10), ("YSKUB", 10)]),
        ],
    };

    public static DoomCycle[] For(string? frame)
    {
        if (string.IsNullOrEmpty(frame) || frame.Length < 4) return [];
        var cycles = Cycles.GetValueOrDefault(frame[..4]);
        if (cycles == null) return [];
        return cycles.Select(cycle => cycle.Name == "Walk" ? cycle with { Steps = Merge(cycle.Steps) } : cycle).ToArray();
    }

    // Doom stores each walk pose as two identical states. Playback uses one step per picture.
    private static (string Frame, int Tics)[] Merge((string Frame, int Tics)[] steps)
    {
        if (steps.Length == 0) return steps;
        var merged = new List<(string Frame, int Tics)>();
        foreach (var step in steps)
        {
            if (merged.Count > 0 && merged[^1].Frame == step.Frame)
            {
                var previous = merged[^1];
                int tics = previous.Tics < 0 || step.Tics < 0 ? -1 : previous.Tics + step.Tics;
                merged[^1] = (previous.Frame, tics);
            }
            else merged.Add(step);
        }
        return [.. merged];
    }

    public static DoomCycle[] For(Sprite sprite) =>
        For(sprite.Family ?? sprite.Frame);
}

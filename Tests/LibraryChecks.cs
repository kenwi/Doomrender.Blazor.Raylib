using Doomrender;

internal static class LibraryChecks
{
    private static Level CheckMap(string name, int minSectors, int isolated = 0)
    {
        var map = Level.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,$"assets/Maps/{name}.json")));
        if (map.Sectors.Count < minSectors || !new Player().Spawn(map)) throw new Exception($"Missing playable {name}");
        var seen = new HashSet<Sector> { map.Sectors[0] };
        var queue = new Queue<Sector>(seen);
        var neighbors = map.Sectors.SelectMany(s => s.Edges.Select(e => (s,e))).ToLookup(pair => pair.e,pair => pair.s);
        while (queue.TryDequeue(out var room))
        {
            foreach (var edge in room.Edges.Where(e => map.Opening(e) == null))
                foreach (var next in neighbors[edge])
                    if (Math.Abs(next.Floor-room.Floor) <= .55f &&
                        Math.Min(next.Ceiling,room.Ceiling)-Math.Max(next.Floor,room.Floor) >= 1.8f &&
                        seen.Add(next)) queue.Enqueue(next);
        }
        var unreachable = map.Sectors.Select((s,i) => (s,i)).Where(pair =>
            !seen.Contains(pair.s) && pair.s.Floor != 4).Select(pair => pair.i).ToArray();
        if (unreachable.Length != 0 || seen.Count + isolated != map.Sectors.Count)
            throw new Exception($"{name} disconnected sectors: {string.Join(',',unreachable)}");
        Console.WriteLine($"PASS  {name} connectivity: {seen.Count} floor sectors");
        return map;
    }

    public static void Run()
    {
        CheckMap("HangarNine", 80);
        CheckMap("E1M1Hangar", 80);
        var map = CheckMap("CinderMeridian", 200, isolated: 4);
        var dir = Directory.CreateTempSubdirectory("doomrender-");
        try
        {
            LocalMaps.Configure(Path.Combine(dir.FullName,"exchange.json"));
            MapLibrary.Write("Vault",map.Json());
            MapLibrary.Write("Atrium",new Level().Json());
            if (!MapLibrary.Names().SequenceEqual(["Atrium","Vault"]) ||
                Level.Parse(MapLibrary.Read("Vault")).Sectors.Count != map.Sectors.Count ||
                Level.Parse(MapLibrary.Read("Atrium")).Sectors.Count != 0 ||
                MapLibrary.ValidName("../outside")) throw new Exception("Named map storage");
            Console.WriteLine("PASS  Save and reopen independent maps");
        }
        finally { dir.Delete(true); }
    }
}

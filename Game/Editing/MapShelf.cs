using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

// Open documents keep independent editor state. Only the active document owns a GPU view.
internal sealed class MapShelf
{
    private static readonly (string Name, string File)[] Examples =
        [("Cinder Meridian", "CinderMeridian"), ("Courtyard", "Courtyard"),
         ("Hangar Nine", "HangarNine"), ("E1M1 - Hangar", "E1M1Hangar")];
    private readonly List<Editor> open = [];
    private enum Panel { Closed, Maps, Save }
    private Panel mode;
    private string[] saves = [];
    private string[] wadMaps = [];
    private string input = "", error = "";
    private int scroll, serial;
    private string? overwrite;
    private Editor? closing;
    private bool clearing;
    public Editor Current { get; private set; } = null!;
    public bool Visible => mode != Panel.Closed;

    public void Start()
    {
        ActiveWad.EnsureDefault();
        wadMaps = ActiveWad.Maps;
        if (wadMaps.Contains("MAP01"))
        {
            try
            {
                OpenWadMap("MAP01");
                return;
            }
            catch (Exception e) { error = e.Message; }
        }
        Example(0);
    }

    private void Example(int index)
    {
        var (name,file) = Examples[index];
        Add(Level.Parse(R.LoadFileText($"assets/Maps/{file}.json")),name);
    }

    private void Add(Level map, string name, string? library = null)
    {
        var editor = new Editor(map) { DocumentName = name, LibraryName = library };
        open.Add(editor);
        Current = editor;
        mode = Panel.Closed;
    }

    public void Import(string text) => Add(Level.Parse(text), $"Import {++serial}");

    public void AcceptWad(string name, byte[] bytes)
    {
        try
        {
            ActiveWad.Use(name, bytes);
            wadMaps = ActiveWad.Maps;
            input = ActiveWad.Name;
            error = "";
            string first = wadMaps.Contains("MAP01") ? "MAP01" : wadMaps[0];
            OpenWadMap(first);
            Current.Notify($"Loaded {ActiveWad.Name}  {wadMaps.Length} maps");
        }
        catch (Exception e)
        {
            error = e.Message;
            mode = Panel.Maps;
            Current.Notify(e.Message);
        }
    }

    private void Show(Panel panel)
    {
        mode = panel;
        scroll = 0;
        closing = null;
        overwrite = null;
        clearing = false;
        input = "";
        error = "";
        while (R.GetCharPressed() > 0) { }
        try { saves = MapLibrary.Names(); }
        catch (Exception e) { saves = []; error = e.Message; }
        if (panel == Panel.Maps)
        {
            ActiveWad.EnsureDefault();
            wadMaps = ActiveWad.Maps;
            if (input.Length == 0) input = ActiveWad.Name;
        }
    }

    private void OpenWadMap(int index) => OpenWadMap(wadMaps[index]);

    private void OpenWadMap(string name)
    {
        if (ActiveWad.Bytes == null) throw new InvalidDataException("No WAD is loaded");
        var converted = DoomMap.Convert(ActiveWad.Bytes, name);
        Add(converted.Map, name);
        Current.Notify(converted.Summary);
    }

    private void LoadWad()
    {
        if (WadFiles.UploadPreferred) WadFiles.Pick();
        else WadFiles.Load(input);
    }

    private void ClearAll()
    {
        if (!clearing && open.Any(doc => doc.Modified))
        {
            clearing = true;
            error = "Unsaved changes. Click Confirm to clear all levels.";
            return;
        }
        Speaker.Stop();
        ActiveWad.Clear();
        open.Clear();
        wadMaps = [];
        input = "";
        clearing = false;
        error = "";
        scroll = 0;
        Add(new Level(), $"Untitled {++serial}");
        mode = Panel.Maps;
        Current.Notify("Cleared levels and WAD data");
    }

    public void Commands()
    {
        if (Current.Busy) return;
        if (Current.NewRequested) Add(new Level(), $"Untitled {++serial}");
        else if (Current.LibraryRequested || R.IsKeyPressed(KeyboardKey.M)) Show(Panel.Maps);
        else if (Current.SaveRequested) QuickSave();
        else if (Current.SaveAsRequested) Show(Panel.Save);
        else if (R.IsKeyPressed(KeyboardKey.F2)) Current = open[(open.IndexOf(Current)+1)%open.Count];
        else if (Current.ImportRequested) MapFiles.Load();
        else if (Current.ExportRequested) Export();
    }

    private void Export()
    {
        mode = Panel.Closed;
        Current.Notify("Export requested");
        MapFiles.Save(Current.Map.Json());
    }

    private void QuickSave()
    {
        if (Current.LibraryName is not { } name)
        {
            Show(Panel.Save);
            input = MapLibrary.ValidName(Current.DocumentName) ? Current.DocumentName : "";
            return;
        }
        MapLibrary.Write(name, Current.Map.Json());
        Current.DocumentName = name;
        Current.SavedRevision = Current.Revision;
        Current.Notify($"Saved {name}");
    }

    private void Save()
    {
        var name = input.Trim();
        if (!MapLibrary.ValidName(name))
        {
            error = "Use 1-32 letters, digits, spaces, - or _.";
            return;
        }
        var existing = MapLibrary.Names().FirstOrDefault(n => n.Equals(name,StringComparison.OrdinalIgnoreCase));
        if (existing != null && overwrite != existing)
        {
            input = overwrite = existing;
            error = "Already saved. Confirm replacement or choose another name.";
            return;
        }
        MapLibrary.Write(name,Current.Map.Json());
        Current.DocumentName = name;
        Current.LibraryName = name;
        Current.SavedRevision = Current.Revision;
        Current.Notify($"Saved {name}");
        mode = Panel.Closed;
    }

    private void Close(Editor doc)
    {
        if (doc.Modified && closing != doc)
        {
            closing = doc;
            error = "Unsaved changes. Click Discard to close this map.";
            return;
        }
        open.Remove(doc);
        if (doc == Current) Current = open[^1];
        closing = null;
        error = "";
        scroll = 0;
    }

    private int Left => (R.GetScreenWidth()-700)/2;
    private int Top => (R.GetScreenHeight()-580)/2;
    private const int Rows = 6;
    private int Count => saves.Length + (mode == Panel.Maps ? open.Count + Examples.Length + wadMaps.Length : 0);

    public void Update()
    {
        if (R.IsKeyPressed(KeyboardKey.Escape)) { mode = Panel.Closed; return; }
        scroll = Math.Clamp(scroll - Math.Sign(R.GetMouseWheelMove()),0,Math.Max(0,Count-Rows));
        try
        {
            if (mode is Panel.Save or Panel.Maps)
            {
                var old = input;
                int limit = mode == Panel.Save ? 32 : 64;
                for (int key = R.GetCharPressed(); key > 0; key = R.GetCharPressed())
                    if (key is >= 32 and < 127 && input.Length < limit) input += (char)key;
                if (R.IsKeyPressed(KeyboardKey.Backspace) && input.Length > 0) input = input[..^1];
                if (input != old) { overwrite = null; clearing = false; error = ""; }
                if (R.IsKeyPressed(KeyboardKey.Enter))
                {
                    if (mode == Panel.Save) { Save(); return; }
                    LoadWad();
                    return;
                }
            }
            if (R.IsMouseButtonPressed(MouseButton.Left)) Layout(false);
        }
        catch (Exception e) { error = e.Message; }
    }

    public void Draw() => Layout(true);

    private void Layout(bool draw)
    {
        var amber = new Color(255,183,78,255);
        var ink = new Color(15,20,27,255);
        var muted = new Color(154,177,194,255);
        bool save = mode == Panel.Save;
        void Text(string value,int x,int y,int size,Color color) =>
            R.DrawText(value,Left+x,Top+y,size,color);
        bool Button(int x,int y,int w,string title,bool accent = false)
        {
            var rect = new Rectangle(Left+x,Top+y,w,34);
            bool hover = R.CheckCollisionPointRec(R.GetMousePosition(),rect);
            if (!draw) return hover;
            R.DrawRectangleRec(rect,accent ? amber : hover ? new Color(59,77,93,255) : new Color(35,46,57,255));
            Text(title,x+12,y+9,16,accent ? ink : Color.RayWhite);
            return false;
        }
        if (draw)
        {
            R.DrawRectangle(0,0,R.GetScreenWidth(),R.GetScreenHeight(),new Color(2,5,9,200));
            R.DrawRectangle(Left,Top,700,580,ink);
            R.DrawRectangle(Left,Top,700,3,amber);
            Text(save ? "Save map as" : "Map library",24,22,26,Color.RayWhite);
            Text(save ? "Type a new name or select a save below" :
                ActiveWad.Name.Length > 0 ? $"WAD  {ActiveWad.Name}    {wadMaps.Length} maps" : "Switch documents or open a separate copy",
                24,59,16,muted);
        }
        if (Button(576,18,100,"Esc  Back")) { mode = Panel.Closed; return; }
        if (save)
        {
            if (draw)
            {
                R.DrawRectangle(Left+24,Top+91,495,34,new Color(42,53,66,255));
                Text(input+"_",34,99,18,Color.RayWhite);
            }
            if (Button(530,91,146,overwrite == null ? "Save map" : "Replace",true)) { Save(); return; }
        }
        else
        {
            if (Button(24,91,170,"Import JSON")) { mode = Panel.Closed; MapFiles.Load(); return; }
            if (Button(204,91,170,"Export JSON")) { Export(); return; }
            if (Button(530,91,146,"Save as",true)) { Show(Panel.Save); return; }
            if (draw)
            {
                R.DrawRectangle(Left+24,Top+132,340,34,new Color(42,53,66,255));
                Text((input.Length == 0 ? "WAD name" : input)+"_",34,140,18,input.Length == 0 ? muted : Color.RayWhite);
            }
            if (Button(374,132,146,WadFiles.UploadPreferred ? "Upload WAD" : "Load WAD",true)) { LoadWad(); return; }
            if (Button(530,132,146,clearing ? "Confirm" : "Clear all")) { ClearAll(); return; }
        }
        int last = Math.Min(Count,scroll+Rows);
        for (int i = scroll; i < last; i++)
        {
            int y = 178 + (i-scroll)*42;
            int wadStart = open.Count + Examples.Length;
            int saveStart = wadStart + wadMaps.Length;
            if (!save && i < open.Count)
            {
                var doc = open[i];
                if (draw) Text(doc == Current ? "ACTIVE" : "OPEN",24,y+10,14,amber);
                if (Button(130,y,434,doc.DocumentName+(doc.Modified ? " *" : "")))
                {
                    Current = doc;
                    mode = Panel.Closed;
                    return;
                }
                if (open.Count > 1 && Button(574,y,102,closing == doc ? "Discard" : "Close"))
                { Close(doc); return; }
            }
            else if (!save && i < wadStart)
            {
                if (draw) Text("BUNDLED",24,y+10,14,muted);
                int index = i-open.Count;
                if (Button(130,y,546,Examples[index].Name)) { Example(index); return; }
            }
            else if (!save && i < saveStart)
            {
                if (draw) Text("WAD",24,y+10,14,muted);
                int index = i-wadStart;
                if (Button(130,y,546,wadMaps[index])) { OpenWadMap(index); return; }
            }
            else
            {
                int slot = save ? i : i-saveStart;
                if (draw) Text("SAVED",24,y+10,14,muted);
                if (!Button(130,y,546,saves[slot])) continue;
                if (save) { input = saves[slot]; overwrite = null; error = ""; }
                else Add(Level.Parse(MapLibrary.Read(saves[slot])),saves[slot],saves[slot]);
                return;
            }
        }
        if (draw)
        {
            Text(Count == 0 ? "No saved maps yet" : $"{scroll+1}-{last} of {Count}    /    Wheel to scroll",
                24,490,16,muted);
            Text(error.Length > 60 ? error[..60]+"..." : error,24,530,16,amber);
        }
        if (scroll > 0 && Button(470,481,96,"Prev")) scroll = Math.Max(0,scroll-Rows);
        if (last < Count && Button(576,481,100,"Next")) scroll = Math.Min(Count-Rows,scroll+Rows);
    }
}

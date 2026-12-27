using Doomrender;
using Rayforge;
using Rayforge.Desktop;
using Raylib_cs;
using R = Raylib_cs.Raylib;

// Replay input through the native game loop without sending keys to other windows.
public sealed class DesktopCheck : GameBase
{
    private readonly StudioGame studio = new();
    private int frame;
    private static readonly string Output = Path.GetFullPath("artifacts");

    public static void Run()
    {
        Directory.CreateDirectory(Output);
        var path = Path.Combine(Output,"desktop.json");
        File.Copy(Path.Combine(Output,"browser.json"),path,true);
        LocalMaps.Configure(path);
        DesktopRunner.Run<DesktopCheck>(new GameOptions
        {
            Width = 1280, Height = 720, Title = "Doomrender checks",
            ConfigFlags = ConfigFlags.FullscreenMode, EnableAudio = false
        });
        if (Level.Parse(File.ReadAllText(path)).Sprites.Count != 9)
            throw new Exception("Expected browser import followed by a sprite edit and save");
        Console.WriteLine("PASS  Native preview and browser map exchange");
    }

    protected override void OnInitialize() => studio.Initialize(Context);

    private static unsafe void Input(int type,int code,int value = 0)
    {
        var e = new AutomationEvent { Type = (uint)type };
        e.Params[0] = code;
        e.Params[1] = value;
        R.PlayAutomationEvent(e);
    }

    public override void Update(float deltaTime)
    {
        // Raylib automation: key up/down 1/2, button up/down 5/6, position 7.
        switch (++frame)
        {
            case 5: Input(2,(int)KeyboardKey.LeftControl); Input(2,(int)KeyboardKey.O); break;
            case 6: Input(1,(int)KeyboardKey.O); Input(1,(int)KeyboardKey.LeftControl); break;
            case 9: Input(2,(int)KeyboardKey.B); break;
            case 10: Input(1,(int)KeyboardKey.B); break;
            case 12: Input(7,450,390); Input(6,0); break;
            case 13: Input(5,0); break;
            case 16: Input(2,(int)KeyboardKey.P); break;
            case 17: Input(1,(int)KeyboardKey.P); break;
            case 20: Input(2,(int)KeyboardKey.W); break;
            case 38: Input(1,(int)KeyboardKey.W); break;
            case 46: Input(2,(int)KeyboardKey.Right); break;
            case 63: Input(1,(int)KeyboardKey.Right); break;
            case 67: Input(2,(int)KeyboardKey.Home); break;
            case 68: Input(1,(int)KeyboardKey.Home); Input(2,(int)KeyboardKey.Right); break;
            case 77: Input(1,(int)KeyboardKey.Right); break;
            case 80: Input(2,(int)KeyboardKey.P); break;
            case 81: Input(1,(int)KeyboardKey.P); break;
            case 83: Input(2,(int)KeyboardKey.LeftControl); Input(2,(int)KeyboardKey.S); break;
            case 84: Input(1,(int)KeyboardKey.S); Input(1,(int)KeyboardKey.LeftControl); break;
            case 86: Input(2,(int)KeyboardKey.Tab); break;
            case 87: Input(1,(int)KeyboardKey.Tab); break;
            case 90: Input(2,(int)KeyboardKey.L); break;
            case 91: Input(1,(int)KeyboardKey.L); break;
            case 94: Input(2,(int)KeyboardKey.R); break;
            case 95: Input(1,(int)KeyboardKey.R); Input(2,(int)KeyboardKey.W); break;
            case 105: Input(1,(int)KeyboardKey.W); break;
            case 107: Input(2,(int)KeyboardKey.R); break;
            case 108: Input(1,(int)KeyboardKey.R); break;
            case 110: Context.Runtime.RequestQuit(); break;
        }
        studio.Update(.1f);
    }

    public override void Draw()
    {
        studio.Draw();
        if (frame is 14 or 19 or 65 or 78 or 89 or 93 or 106)
        {
            var image = R.LoadImageFromScreen();
            R.ExportImage(image,Path.Combine(Output,$"native-{frame}.png"));
            R.UnloadImage(image);
        }
    }

    public override void Dispose() => studio.Dispose();
}

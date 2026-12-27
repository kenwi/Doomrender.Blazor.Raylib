using Doomrender;
using Rayforge;
using Rayforge.Desktop;
using Raylib_cs;
using R = Raylib_cs.Raylib;

// Replay input through the native game loop without sending keys to other windows.
public sealed class DesktopCheck : GameBase
{
    private readonly StudioGame studio = new();
    private SceneRenderer? showcase;
    private Dictionary<Edge,DoorMotion>? doors;
    private static readonly (string Name, System.Numerics.Vector3 Eye, System.Numerics.Vector3 Target)[] Views =
    [
        ("forge", new(37,3.7f,0), new(44,.5f,-4)),
        ("cathedral", new(44,1.6f,32), new(44,3,61)),
        ("grotto", new(-44,1.6f,-32), new(-46,2,-52)),
        ("breach", new(82,1,8), new(74,-1,21)),
        ("lab", new(-12,1.6f,-44), new(-2,2,-48)),
        ("hangar-causeway", new(-2,5,54), new(9,0,54)),
        ("hangar-start", new(0,1.6f,0), new(8,1.6f,0)),
        ("hangar-window", new(9,1.65f,7.5f), new(10.5f,1,9)),
        ("door-closed", new(27.4f,1.6f,10.75f), new(28.5f,1.4f,14)),
        ("door-opening", new(27.4f,1.6f,10.75f), new(28.5f,1.4f,14)),
        ("lift-lowered", new(-3,2.1f,8), new(-5,-1,2))
    ];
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
            case 5: Input(2,(int)KeyboardKey.LeftControl); Input(2,(int)KeyboardKey.LeftShift); Input(2,(int)KeyboardKey.O); break;
            case 6: Input(1,(int)KeyboardKey.O); Input(1,(int)KeyboardKey.LeftShift); Input(1,(int)KeyboardKey.LeftControl); break;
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
            case 83: Input(2,(int)KeyboardKey.LeftControl); Input(2,(int)KeyboardKey.LeftShift); Input(2,(int)KeyboardKey.S); break;
            case 84: Input(1,(int)KeyboardKey.S); Input(1,(int)KeyboardKey.LeftShift); Input(1,(int)KeyboardKey.LeftControl); break;
            case 86: Input(2,(int)KeyboardKey.Tab); break;
            case 87: Input(1,(int)KeyboardKey.Tab); break;
            case 90: Input(2,(int)KeyboardKey.L); break;
            case 91: Input(1,(int)KeyboardKey.L); break;
            case 94: Input(2,(int)KeyboardKey.R); break;
            case 95: Input(1,(int)KeyboardKey.R); Input(2,(int)KeyboardKey.W); break;
            case 105: Input(1,(int)KeyboardKey.W); break;
            case 107: Input(2,(int)KeyboardKey.R); break;
            case 108: Input(1,(int)KeyboardKey.R); break;
            case 110:
                showcase = new SceneRenderer();
                showcase.Rebuild(Level.Parse(File.ReadAllText("assets/Maps/CinderMeridian.json")));
                break;
            case 115:
                var hangar = Level.Parse(File.ReadAllText("assets/Maps/E1M1Hangar.json"));
                showcase!.Rebuild(hangar);
                doors = new WalkSpace(hangar).Doors;
                break;
            case 120:
                var yard = Level.Parse(File.ReadAllText("assets/Maps/Courtyard.json"));
                yard.Sectors[0].Lift = new LiftSettings(-2);
                var passenger = new Player();
                if (!passenger.Spawn(yard)) throw new Exception("Lift spawn failed");
                showcase!.Rebuild(passenger.PlayMap!);
                for (int i = 0; i < 4; i++) passenger.Advance(.25f,default,use:i == 0);
                doors = null;
                break;
        }
        if (frame >= 109+Views.Length) Context.Runtime.RequestQuit();
        if (frame >= 110) return;
        studio.Update(.1f);
    }

    public override void Draw()
    {
        if (showcase != null)
        {
            var (name,eye,target) = Views[frame-110];
            if (name == "door-opening")
            {
                System.Numerics.Vector2 position = new(28.5f,13.1f);
                DoorMotion.Use(doors!.Values,position,System.Numerics.Vector2.UnitY);
                foreach (var door in doors.Values) door.Advance(position,.125f);
            }
            var texture = R.LoadRenderTexture(1280,720);
            R.BeginDrawing();
            R.BeginTextureMode(texture);
            showcase.Draw(new Camera3D(eye,target,System.Numerics.Vector3.UnitY,72,CameraProjection.Perspective),true,doors);
            R.EndTextureMode();
            R.DrawTexturePro(texture.Texture,new Rectangle(0,0,1280,-720),
                new Rectangle(0,0,R.GetScreenWidth(),R.GetScreenHeight()),default,0,Color.White);
            R.EndDrawing();
            var view = R.LoadImageFromTexture(texture.Texture);
            R.ImageFlipVertical(ref view);
            R.ExportImage(view,Path.Combine(Output,$"{name}.png"));
            R.UnloadImage(view);
            R.UnloadRenderTexture(texture);
            return;
        }
        studio.Draw();
        if (frame is 14 or 19 or 65 or 78 or 89 or 93 or 106)
        {
            var image = R.LoadImageFromScreen();
            R.ExportImage(image,Path.Combine(Output,$"native-{frame}.png"));
            R.UnloadImage(image);
        }
    }

    public override void Dispose()
    {
        showcase?.Dispose();
        studio.Dispose();
    }
}

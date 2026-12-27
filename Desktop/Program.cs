using Rayforge;
using Rayforge.Desktop;
using Doomrender;

// Resolve relative overrides before Rayforge switches to the executable directory.
var mapPath = Environment.GetEnvironmentVariable("DOOMRENDER_MAP_PATH");
if (string.IsNullOrWhiteSpace(mapPath))
{
    var data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
        Environment.SpecialFolderOption.DoNotVerify);
    mapPath = Path.Combine(data, "Doomrender", "map.json");
}
LocalMaps.Configure(mapPath);

var options = new GameOptions
{
    Title = "Doomrender",
    Width = 1280,
    Height = 720,
    ScaleMode = CanvasScaleMode.Fit,
    AssetMode = AssetMode.Bundled,
    EnableAudio = false,
};
if (Environment.GetEnvironmentVariable("DOOMRENDER_FULLSCREEN") is "1" or "true")
    options.ConfigFlags |= Raylib_cs.ConfigFlags.FullscreenMode;

DesktopRunner.Run<StudioGame>(options);

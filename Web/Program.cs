using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using Rayforge;
using Rayforge.Web;
using Doomrender;
using Doomrender.Blazor.Raylib.Web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddRayforge<StudioGame>(options =>
{
    options.Title = "Doomrender";
    options.Width = 1280;
    options.Height = 720;
    options.ScaleMode = CanvasScaleMode.Fill;
    options.AssetMode = AssetMode.Bundled;

    options.EnableAudio = false;
    options.RequireUserGesture = false;
});

var host = builder.Build();
await BrowserMaps.ConfigureAsync(host.Services.GetRequiredService<IJSRuntime>());
await host.RunAsync();

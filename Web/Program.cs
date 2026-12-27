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
var js = host.Services.GetRequiredService<IJSRuntime>();
var files = await js.InvokeAsync<IJSInProcessObjectReference>("import", "./mapFiles.js");
MapFiles.Configure(
    json => files.InvokeVoid("save", json),
    () => files.InvokeAsync<string?>("load"));
MapLibrary.Configure(
    () => files.Invoke<string[]>("names"),
    name => files.Invoke<string?>("read", name) ?? throw new FileNotFoundException($"Map '{name}' not found."),
    (name, json) => files.InvokeVoid("write", name, json));
var preview = await js.InvokeAsync<IJSInProcessObjectReference>("import", "./preview.js");
Preview.ModeChanged = active => preview.InvokeVoid("setPreview", active);
Preview.FaceEditChanged = active => preview.InvokeVoid("setFaceEdit", active);
await host.RunAsync();

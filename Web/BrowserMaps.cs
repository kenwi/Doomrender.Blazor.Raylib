using Microsoft.JSInterop;

namespace Doomrender.Blazor.Raylib.Web;

internal static class BrowserMaps
{
    public static async Task ConfigureAsync(IJSRuntime js)
    {
        var files = await ImportAsync(js, "./mapFiles.js");
        MapFiles.Configure(json => Save(files, json), () => LoadAsync(files));
        MapLibrary.Configure(() => Names(files), name => Read(files, name), (name, json) => Write(files, name, json));

        var preview = await ImportAsync(js, "./preview.js");
        Preview.ModeChanged = active => SetPreview(preview, active);
        Preview.FaceEditChanged = active => SetFaceEdit(preview, active);
    }

    private static async Task<IJSInProcessObjectReference> ImportAsync(IJSRuntime js, string path)
    {
        try
        {
            return await js.InvokeAsync<IJSInProcessObjectReference>("import", path);
        }
        catch (JSDisconnectedException)
        {
            throw;
        }
        catch (JSException error)
        {
            throw new InvalidOperationException($"Could not load {path}.", error);
        }
    }

    private static void Save(IJSInProcessObjectReference files, string json)
    {
        try
        {
            files.InvokeVoid("save", json);
        }
        catch (JSDisconnectedException error)
        {
            throw new InvalidOperationException("The browser runtime disconnected.", error);
        }
        catch (JSException error)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    private static async ValueTask<string?> LoadAsync(IJSInProcessObjectReference files)
    {
        try
        {
            return await files.InvokeAsync<string?>("load");
        }
        catch (JSDisconnectedException)
        {
            return null;
        }
        catch (JSException error)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    private static string[] Names(IJSInProcessObjectReference files)
    {
        try
        {
            return files.Invoke<string[]>("names");
        }
        catch (JSDisconnectedException error)
        {
            throw new InvalidOperationException("The browser runtime disconnected.", error);
        }
        catch (JSException error)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    private static string Read(IJSInProcessObjectReference files, string name)
    {
        try
        {
            return files.Invoke<string?>("read", name)
                ?? throw new FileNotFoundException($"Map '{name}' not found.");
        }
        catch (JSDisconnectedException error)
        {
            throw new InvalidOperationException("The browser runtime disconnected.", error);
        }
        catch (JSException error)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    private static void Write(IJSInProcessObjectReference files, string name, string json)
    {
        try
        {
            files.InvokeVoid("write", name, json);
        }
        catch (JSDisconnectedException error)
        {
            throw new InvalidOperationException("The browser runtime disconnected.", error);
        }
        catch (JSException error)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    private static void SetPreview(IJSInProcessObjectReference preview, bool active)
    {
        try
        {
            preview.InvokeVoid("setPreview", active);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException error)
        {
            Console.Error.WriteLine(error.Message);
        }
    }

    private static void SetFaceEdit(IJSInProcessObjectReference preview, bool active)
    {
        try
        {
            preview.InvokeVoid("setFaceEdit", active);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException error)
        {
            Console.Error.WriteLine(error.Message);
        }
    }
}

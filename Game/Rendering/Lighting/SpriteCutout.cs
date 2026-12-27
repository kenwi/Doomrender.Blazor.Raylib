using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class SpriteCutout : IDisposable
{
    // Unlit billboards still need alpha discard so empty texels do not write depth.
    private const string Web = """
        #version 100
        precision mediump float;
        varying vec2 fragTexCoord;
        varying vec4 fragColor;
        #define SAMPLE texture2D
        #define OUTPUT gl_FragColor
        """;

    private const string Desktop = """
        #version 330
        in vec2 fragTexCoord;
        in vec4 fragColor;
        out vec4 finalColor;
        #define SAMPLE texture
        #define OUTPUT finalColor
        """;

    private const string Fragment = """
        uniform sampler2D texture0;
        void main()
        {
            vec4 texel = SAMPLE(texture0, fragTexCoord);
            if (texel.a < 0.5) discard;
            OUTPUT = texel * fragColor;
        }
        """;

    public Shader Shader { get; private set; }
    private bool attempted;

    public unsafe bool EnsureLoaded(Shader defaultShader)
    {
        if (!attempted)
        {
            attempted = true;
            string header = OperatingSystem.IsBrowser() ? Web : Desktop;
            Shader shader;
            fixed (byte* source = System.Text.Encoding.UTF8.GetBytes(header + "\n" + Fragment + "\0"))
                shader = R.LoadShaderFromMemory(null, (sbyte*)source);
            if (shader.Id != defaultShader.Id && R.IsShaderValid(shader)) Shader = shader;
        }
        return Shader.Id != 0;
    }

    public void Dispose()
    {
        if (Shader.Id != 0) R.UnloadShader(Shader);
        Shader = default;
    }
}

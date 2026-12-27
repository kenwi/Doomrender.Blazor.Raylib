using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class SectorLighting : IDisposable
{
    // Both versions use Raylib's default vertex shader, including for billboards.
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
            // Cutout sprites must not write depth through transparent texels.
            if (texel.a < 0.5) discard;
            // Reciprocal clip W gives perspective view depth in map units.
            float depth = 1.0 / gl_FragCoord.w;
            float band = floor(max(depth - 2.0, 0.0) / 1.5);
            float attenuation = max(0.125, 1.0 - band / 24.0);
            OUTPUT = vec4(texel.rgb * fragColor.rgb * attenuation, texel.a);
        }
        """;

    public static Color Tint(int light, float contrast = 1)
    {
        int value = Math.Clamp((int)MathF.Round(light * contrast), 0, 255);
        return new Color(value, value, value, 255);
    }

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
            // Raylib can return its shared default program on compilation failure.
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

using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal static partial class PixelArt
{
    private static Color Shade(int rgb, int light) => new(
        Math.Clamp((rgb >> 16)+light,0,255),
        Math.Clamp(((rgb >> 8)&255)+light,0,255),
        Math.Clamp((rgb&255)+light,0,255),255);

    private static unsafe Texture2D Paint(Func<int,int,Color> pixel)
    {
        var image = R.GenImageColor(64,64,Color.Blank);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                ((Color*)image.Data)[y*64+x] = pixel(x,y);
        var texture = R.LoadTextureFromImage(image);
        R.UnloadImage(image);
        return texture;
    }

    public static Texture2D Surface(int index)
    {
        var random = new Random(47+index);
        return Paint((x,y) =>
        {
            var grain = random.Next(-11,12);
            if (index >= 4) return IndustrialSurface(index,x,y,grain);
            if (index == 3)
                return Shade(0xb49264,grain + (int)(6*Math.Sin((x+y*3)*Math.PI/16)));
            int row = index == 0 ? 8 : 32;
            int u = (x + (index == 0 ? y/8%2*16 : 0))%32;
            int v = y%row;
            if (u == 0 || v == 0) return Shade(0x302e32,grain/2);
            if (index == 2)
            {
                if (u is 3 or 29 && v is 3 or 29) return Shade(0xd6b478,0);
                if (v is >= 11 and <= 21 && u is > 5 and < 27 && v%3 != 0)
                    return Shade(0x24282d,grain);
            }
            int bevel = u == 1 || v == 1 ? 26 : u == 31 || v == row-1 ? -25 : 0;
            int tint = index switch { 0 => 0xab6950, 1 => 0x667586, _ => 0x727d78 };
            return Shade(tint,grain+bevel+((x-u)*3+y-v)%23-10);
        });
    }

    public static Texture2D Sprite(int index) => Paint((x,y) =>
    {
        if (index >= 3) return IndustrialProp(index,x,y);
        int dx = x-32, r = Math.Abs(dx);
        int noise = (x*47+y*7+x*y)%13;
        if (index == 2)
        {
            for (int i = 0; i < 4; i++)
            {
                int height = y-2-i*10;
                if (height >= 0 && height <= 18+i*2 && r < height*(.55f+i*.16f)+noise/5)
                    return Shade(0x235447,noise*2-dx/2-height);
            }
            return r < 4 && y > 40 ? Shade(0x643621,noise-dx*5) : Color.Blank;
        }
        if (index == 1)
        {
            if (y is > 3 and < 24 && r < 10 && y > r)
                return Shade(r < 4 ? 0xfff6ac : 0xff8323,noise);
            if (r < (y is >= 24 and < 30 || y > 57 ? 12 : 5) && y >= 24)
                return Shade(0x494553,noise-dx*3);
            return Color.Blank;
        }
        if (r > 20 || y < 9+r*r/100 || y > 63-r*r/100) return Color.Blank;
        int band = y+r*r/100;
        int color = band is < 16 or 24 or 25 or 46 or 47 or > 59 ? 0x474048 :
            band is >= 30 and <= 40 ? ((x+y)/7%2 == 0 ? 0xfaba35 : 0x332f35) : 0x9c4033;
        return Shade(color,noise-Math.Abs(dx+6)*3+14);
    });
}

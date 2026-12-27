using Raylib_cs;

namespace Doomrender;

internal static partial class PixelArt
{
    private static Color IndustrialProp(int index, int x, int y)
    {
        int dx = x-32, r = Math.Abs(dx);
        int grain = (x*37+y*17+x*y*3)%17-8;
        Color Metal(int width, int light = 0) => r > width ? Color.Blank :
            Shade(r == width ? 0x191923 : dx == -width/2 ? 0xb2a999 : 0x575665,
                grain+light-Math.Abs(dx+width/3)*45/width);

        switch (index)
        {
            case 3:
                if (y < 32)
                {
                    int flicker = Waves(x/2,y)/4;
                    int flame = Math.Min(Math.Abs(dx+flicker)-y/3,
                        Math.Min(Math.Abs(dx+11-y/7)-(y-12)/3,
                            Math.Abs(dx-14+y/8)-(y-9)/3));
                    if (flame >= 0)
                        return (x,y) is (23,8) or (24,9) or (45,5) or (17,17)
                            ? Shade(0xffac32,0) : Color.Blank;
                    return Shade(flame == -1 ? 0xf54813 : y > 20 && r < y-18 ?
                        0xfff7a0 : 0xffa51d,grain);
                }
                if (y < 36) return Metal(21,y == 32 ? 95 : 10);
                if (y < 46)
                {
                    if (r < 17-(y-36) && r%6 < 3 && y < 43)
                        return Shade(0xff6920,grain-(y-36)*8);
                    return Metal(19-(y-36),35-(y-36)*6);
                }
                return Metal(y < 49 ? 10 : y < 57 ? 6 : y < 60 ? 12 : 16,
                    y is 46 or 57 or 60 ? 35 : -5);
            case 4:
                if (y < 34) return Crate(x-12,y-4,0xac713b,grain);
                return x < 32 ? Crate(x-2,y-34,0x717658,grain) :
                    Crate(x-32,y-34,0x976038,grain);
            case 5:
                if (y > 57 && r <= 20-(63-y)/2)
                    return Shade(0x34456c,grain+Waves(x,y)-dx);
                // Two shorter splinters cross in front of the main prism.
                int left = dx+22-(y-25)/3, right = dx-19+(y-34)/3;
                if (y >= 25 && Math.Abs(left) <= Math.Min(6,(y-25)/2))
                    return Shade(left < -1 ? 0xb0ffff : left < 3 ? 0x21bdff : 0x204bb9,grain-y/3);
                if (y >= 34 && Math.Abs(right) <= Math.Min(5,(y-34)/2))
                    return Shade(right < 0 ? 0x65faff : 0x225bd6,grain-y/3);
                int axis = dx-5+y/9;
                if (y < 2 || Math.Abs(axis) > Math.Min(11,(y-2)*2/3)) return Color.Blank;
                int blue = y < 21-Math.Abs(axis)/2 ? (axis < 0 ? 0xdfffff : 0x58dfff) :
                    axis < -5 ? 0x358fea : axis < -3 ? 0xc6ffff :
                    axis < 4 ? 0x36eaff : axis == 4 ? 0x88fbff : 0x234dcc;
                return Shade(blue,grain/2-(y-25)+(y+axis == 35 ? 40 : 0));
            case 6:
                if (y < 8)
                {
                    if (y >= 2 && dx is >= 5 and <= 14) return Metal(15,15);
                    return y < 3 ? Color.Blank : Metal(5);
                }
                int band = y-r*r/90;
                if (band < 8 || y > 63-r*r/100) return Color.Blank;
                if (band < 15 || y >= 55-r*r/100 || y is 24 or 25 or 46 or 47)
                    return Metal(19,band == 8 || y is 24 or 46 or 55 ? 50 : 0);
                if (r > 13) return Metal(17);
                if (dx is >= 5 and <= 10 && y%4 == 0) return Shade(0x153936,grain);
                int level = 31+Waves(x,0)/6;
                int fluid = y < level ? 0x1e5245 : y == level || (x*y)%83 == 1 ?
                    0xeaff86 : 0x6ee92c;
                return Shade(dx is -9 or -8 ? 0xc2ffca : fluid,grain-3*Math.Abs(dx+4));
            case 7:
                if (y < 2) return Color.Blank;
                if (y < 13 || y > 51)
                {
                    int tier = y < 13 ? y-2 : 63-y;
                    if (r > 17-tier/3) return Color.Blank;
                    return Shade(tier is 4 or 5 ? 0xb98239 : 0x676272,
                        grain-dx+(tier%4 == 0 ? 30 : tier%4 == 3 ? -32 : 0));
                }
                if (r > 11) return Color.Blank;
                int inset = r*2+Math.Abs(y-29);
                if (inset <= 11)
                    return Shade(inset >= 9 ? 0xd49b45 : inset >= 6 ? 0x27182b :
                        dx < 0 ? 0xff7043 : 0xa92020,grain);
                return Shade(0x635f70,grain-dx*2+(x%5 == 0 ? -32 : x%5 == 1 ? 24 : 0));
            case 8:
                if (y < 5) return Color.Blank;
                if (y < 36)
                {
                    if (r > 22-Math.Max(0,8-y)) return Color.Blank;
                    if (r <= 17 && y is >= 10 and <= 30)
                    {
                        bool text = y%3 == 1 && x > 17 && x < 42-y*7%13 && x%5 != 0;
                        bool bars = x is > 36 and < 48 && x%3 != 0 && y > 27-x*7%14;
                        return Shade(text || bars ? 0x74ffe2 : 0x07343a,grain/2);
                    }
                    if (y == 33 && dx is 12 or 15 or 18) return Shade(0xffb12d,grain);
                    return Metal(22,y is 5 or 9 ? 42 : 0);
                }
                if (y < 45)
                    return r < 19 && y%3 != 0 && x%4 != 0 ? Shade(0x213138,grain) :
                        Metal(22+(y-36)/3,32);
                return Metal(y < 48 ? 24 : y < 60 ? 11 : 18,y == 60 ? 35 : -12);
            case 9:
                if (y < 3) return Color.Blank;
                if (y < 13) return Metal(y < 7 ? 3 : y+1,y == 12 ? 45 : 0);
                if (y < 31)
                {
                    if (r > 10 || r == 6 || y == 25) return Metal(11);
                    return Shade(r < 4 ? 0xffffbf : r < 6 ? 0xffd34c : 0xff8b17,
                        grain-Math.Abs(y-21)*3);
                }
                return Metal(y < 34 ? 13 : y < 38 ? 8 : y < 56 ? 3 : y < 61 ? 7 : 12,
                    y is 31 or 56 or 61 ? 45 : 0);
            default: throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    private static Color Crate(int x, int y, int wood, int grain)
    {
        if (x is < 0 or > 29 || y < 0) return Color.Blank;
        int a = Math.Min(x,29-x), b = Math.Min(y,29-y);
        if (a == 0 || b == 0) return Shade(0x211c24,grain);
        if (a <= 5 && b <= 5)
            return Shade(a == 3 && b == 3 ? 0xe6c391 : 0x54515a,grain);
        if (a < 4 || b < 4 || Math.Abs(a-b) < 2)
            return Shade(wood,grain+(x == 1 || y == 1 || a == b+1 ? 42 : 5));
        if (x is >= 11 and <= 18 && y is >= 5 and <= 9)
            return Shade(y == 7 && x%2 == 0 ? 0x453530 : 0xeece93,grain);
        return Shade(wood,grain-(x%5 == 0 ? 55 : 28));
    }
}

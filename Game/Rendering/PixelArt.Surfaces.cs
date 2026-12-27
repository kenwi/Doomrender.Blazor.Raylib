using Raylib_cs;

namespace Doomrender;

internal static partial class PixelArt
{
    private static Color IndustrialSurface(int index, int x, int y, int grain)
    {
        int u = x%32, v = y%32;
        int a = Math.Min(u,31-u), b = Math.Min(v,31-v);
        int rim = Math.Min(a,b);
        int bevel = u == 1 || v == 1 ? 34 : rim == 1 ? -35 : 0;
        bool bolt = Math.Abs(a-3)+Math.Abs(b-3) <= 1;
        switch (index)
        {
            case 4: // Verdigris collects in seams and runs down from rivets.
                if (rim == 0) return Shade(0x231e20,grain);
                if (bolt) return Shade(v is 2 or 27 ? 0xffcb87 : 0x503024,grain);
                int oxide = Waves(x,y)+grain+Math.Max(0,6-rim)*4;
                if (a is 3 or 4 && v < 15) oxide += 20-v;
                int copper = oxide > 26 ? 0x62a68a : oxide > 15 ? 0x357569 :
                    oxide > 9 ? 0x674839 : 0xb36a40;
                return Shade(copper,grain+bevel+10-v/2+(rim == 5 ? -14 : 0));
            case 5:
            case 7:
            case 12:
                return Mineral(index,x,y,grain);
            case 6: // Staggered masonry with a pointed arch and inset lozenge.
                u = (x+y/32*16)%32;
                int side = Math.Min(u,31-u);
                if (side == 0 || b == 0) return Shade(0x100f19,grain/2);
                int arch = Math.Min(side-5,Math.Min(v-3-(15-side),26-v));
                int gem = Math.Abs(side-15)*2+Math.Abs(v-17);
                int relief = arch switch
                {
                    -1 => -24, 0 => 35, 1 => 10, 2 => -30,
                    > 2 => gem <= 6 ? (u < 16 ? 30 : 4) : -14,
                    _ => 0
                };
                return Shade(0x494452,grain+relief+(v == 1 || u == 1 ? 24 :
                    v == 30 || u == 30 ? -23 : 0));
            case 8:
                int tube = Math.Max(a-5,Math.Max(7-y,y-56));
                if (tube <= 0 && y%16 != 0)
                    return Shade(a < 2 ? 0xf4ffff : a < 4 ? 0x66eaff : 0x238aff,grain/3);
                if (y is 0 or 63 || tube == 1) return Shade(0x10182c,grain);
                if (a > 10 && b is > 5 and < 13 && v%3 != 0) return Shade(0x111a29,grain);
                return Shade(tube < 5 ? 0x2662a2 : 0x354967,grain+(a is 8 or 14 ? 20 : 0));
            case 9:
                int diamond = Math.Abs(u-16)+Math.Abs(v-16);
                int step = a/3+b/3;
                int gold = b switch
                {
                    0 => 0x301b19, 1 or 4 => 0xffdc80, 2 or 3 => 0xb67329,
                    5 => 0x583322, _ => diamond switch
                    {
                        < 4 => u < 16 ? 0x5ad7bb : 0x136960,
                        4 or 9 => v < 16 ? 0xffe39a : 0x985321,
                        < 9 => 0x603817, _ => step%2 == 0 ? 0x6a3516 : 0xd79938
                    }
                };
                return Shade(gold,grain+(v%3 == 0 ? 9 : -4));
            case 10:
                int edge = Math.Min(x,63-x), rail = Math.Min(y,63-y);
                if (rail < 2 || edge < 2) return Shade(0x211b22,grain);
                if (rail is 3 or 12) return Shade(0xa79c86,grain);
                if (rail is >= 4 and <= 10)
                    return Shade((edge+rail)%14 < 7 ? 0xffb836 : 0x252129,grain-rail);
                int cut = Math.Min(edge-8,Math.Min(rail-17,edge+rail-31));
                if ((x*3+y*5)%71 < 3 && grain > -4) return Shade(0xb29278,grain);
                if (cut is 0 or 1) return Shade(0x53191e,grain);
                if (edge > 24 && b < 3) return Shade(b == 1 ? 0xff6232 : 0x301922,grain);
                return Shade(cut < 0 ? 0x8a302d : 0xc24331,grain+(cut == 2 ? 35 : -y/5));
            case 11:
                if (bolt) return Shade(v is 2 or 27 ? 0xf2eaca : 0x393941,grain);
                if (rim < 2) return Shade(0x626c76,grain+bevel);
                int rib = Math.Min((x+y)%16,(x-y+64)%16);
                return Shade(rib switch
                {
                    0 => 0xb0b8bc, 1 or 2 => 0x737d84, 3 => 0x353b48, _ => 0x10151f
                },grain/2);
            case 13:
                if (rim == 0 || a+b < 4) return Shade(0x495466,grain/2);
                if (u is >= 5 and <= 12 && v is 5 or 6)
                    return Shade(u < 8 ? 0x21dbc6 : 0x48576a,grain/3);
                if (v is 24 or 25 && u is > 19 and < 28 && u%2 == 1)
                    return Shade(0x969a99,grain/3);
                return Shade(0xe4e2d4,grain/3+bevel+6-v/3);
            default: throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    private static int Waves(int x, int y) => (int)(
        9*Math.Sin((x+2*y)*Math.PI/16)+7*Math.Cos((3*x-y)*Math.PI/32)
        +5*Math.Sin((5*x+3*y)*Math.PI/8));

    // Wrap cell seeds every four blocks, keeping distances continuous across tile edges.
    private static Color Mineral(int index, int x, int y, int grain)
    {
        int wave = Waves(x,y);
        if (index != 12)
        {
            x += wave/5;
            y += Waves(y,x)/5;
        }
        int first = int.MaxValue, second = int.MaxValue, facet = 0;
        for (int j = (y>>4)-2; j <= (y>>4)+2; j++)
        for (int i = (x>>4)-2; i <= (x>>4)+2; i++)
        {
            int seed = (i&3)+4*(j&3);
            int dx = x-i*16-3-(seed*7+seed*seed)%11;
            int dy = y-j*16-3-(seed*3+seed*seed*2)%11;
            int distance = dx*dx+dy*dy;
            if (distance < first)
            {
                second = first;
                first = distance;
                facet = seed*13%27-dx-dy;
            }
            else second = Math.Min(second,distance);
        }
        double seam = Math.Sqrt(second)-Math.Sqrt(first);
        if (index == 5)
        {
            if (first is >= 5 and <= 10) return Shade(0xe1ff69,grain);
            int foam = wave+grain/2-(int)seam;
            return Shade(foam > 12 ? 0xc2ff32 : foam > 3 ? 0x7be719 :
                foam > -9 ? 0x42af18 : 0x17652a,grain/2+facet/2);
        }
        if (index == 7)
            return Shade(seam switch
            {
                < 1 => 0xffef76, < 3 => 0xff9217, < 5 => 0xeb4210,
                < 7 => 0x902013, _ => 0x331b22
            },grain+wave/2);
        return Shade(seam < 1 ? 0xc1efff : seam < 2 ? 0x386190 :
            (x+y*2)%17 < 2 ? 0x7bb4db : 0x5685b6,grain/2+facet);
    }
}

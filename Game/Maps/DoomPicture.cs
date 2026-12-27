namespace Doomrender;

public sealed class DoomPicture
{
    public int Width { get; }
    public int Height { get; }
    public int Left { get; }
    public int Top { get; }
    public byte[] Rgba { get; }

    private DoomPicture(int width, int height, int left, int top, byte[] rgba)
    {
        Width = width;
        Height = height;
        Left = left;
        Top = top;
        Rgba = rgba;
    }

    public static DoomPicture Decode(ReadOnlySpan<byte> patch, ReadOnlySpan<byte> playpal)
    {
        if (patch.Length < 8) throw new InvalidDataException("Picture header is truncated");
        if (playpal.Length < 768) throw new InvalidDataException("PLAYPAL is truncated");
        int width = BitConverter.ToInt16(patch);
        int height = BitConverter.ToInt16(patch[2..]);
        int left = BitConverter.ToInt16(patch[4..]);
        int top = BitConverter.ToInt16(patch[6..]);
        if (width <= 0 || height <= 0 || width > 4096 || height > 4096)
            throw new InvalidDataException("Picture size is invalid");
        if (patch.Length < 8 + width * 4) throw new InvalidDataException("Picture columns are truncated");
        var rgba = new byte[width * height * 4];
        for (int x = 0; x < width; x++)
        {
            int column = BitConverter.ToInt32(patch[(8 + x * 4)..]);
            if (column < 0 || column >= patch.Length) throw new InvalidDataException("Picture column is out of range");
            int i = column;
            while (i < patch.Length)
            {
                int topDelta = patch[i++];
                if (topDelta == 255) break;
                if (i >= patch.Length) throw new InvalidDataException("Picture post is truncated");
                int length = patch[i++];
                i++;
                if (i + length + 1 > patch.Length) throw new InvalidDataException("Picture pixels are truncated");
                for (int p = 0; p < length; p++)
                {
                    int y = topDelta + p;
                    if ((uint)y >= (uint)height) continue;
                    int color = patch[i + p] * 3;
                    int o = (y * width + x) * 4;
                    rgba[o] = playpal[color];
                    rgba[o + 1] = playpal[color + 1];
                    rgba[o + 2] = playpal[color + 2];
                    rgba[o + 3] = 255;
                }
                i += length + 1;
            }
        }
        return new DoomPicture(width, height, left, top, rgba);
    }
}

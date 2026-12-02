namespace ImageEffects.Core.Effects;

internal static class BoxBlur
{
    public static void Apply(RasterImage img, int radius)
    {
        if (radius <= 0) return;
        var tmp = new byte[img.Pixels.Length];
        // горизонтальный проход: строки
        Pass(img.Pixels, tmp, img.Height, img.Width, 4, img.Stride, 0, radius);
        // вертикальный проход: столбцы
        Pass(tmp, img.Pixels, img.Width, img.Height, img.Stride, 4, 0, radius);
    }

    // lines - число линий, length - длина линии, step - шаг по линии (в байтах),
    // lineStep - сдвиг между линиями (в байтах)
    private static void Pass(byte[] src, byte[] dst, int lines, int length,
                             int step, int lineStep, int _, int r)
    {
        int window = 2 * r + 1;
        Parallel.For(0, lines, line =>
        {
            int start = line * lineStep;
            for (int c = 0; c < 4; c++)
            {
                long sum = 0;
                for (int k = -r; k <= r; k++)
                    sum += src[start + Math.Clamp(k, 0, length - 1) * step + c];

                for (int pos = 0; pos < length; pos++)
                {
                    dst[start + pos * step + c] = (byte)(sum / window);
                    int add = Math.Min(pos + r + 1, length - 1);
                    int rem = Math.Max(pos - r, 0);
                    sum += src[start + add * step + c] - src[start + rem * step + c];
                }
            }
        });
    }
}
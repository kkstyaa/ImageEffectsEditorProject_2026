namespace ImageEffects.Core.Effects;

public sealed class BlurEffect : EffectBase
{
    private readonly EffectParameter _radius;

    public BlurEffect() : base("blur", "Размытие")
        => _radius = AddParameter("radius", "Радиус", 0, 30, 5);

    protected override void ApplyCore(RasterImage image)
        => BoxBlur.Apply(image, (int)Math.Round(_radius.Value));
}

public sealed class SharpenEffect : EffectBase
{
    private readonly EffectParameter _amount;

    public SharpenEffect() : base("sharpen", "Резкость")
        => _amount = AddParameter("amount", "Сила", 0, 100, 50);

    protected override void ApplyCore(RasterImage image)
    {
        double k = _amount.Value / 50.0;
        if (k <= 0) return;

        using var _ = new NoOp();
        var blurred = image.Clone();
        BoxBlur.Apply(blurred, 2);

        byte[] px = image.Pixels;
        byte[] bl = blurred.Pixels;
        int stride = image.Stride;
        int width = image.Width;

        Parallel.For(0, image.Height, y =>
        {
            int i = y * stride;
            for (int x = 0; x < width; x++, i += 4)
                for (int c = 0; c < 3; c++)
                    px[i + c] = ToByte(px[i + c] + k * (px[i + c] - bl[i + c]));
        });
    }

    private sealed class NoOp : IDisposable { public void Dispose() { } }
}

public sealed class PixelateEffect : EffectBase
{
    private readonly EffectParameter _size;

    public PixelateEffect() : base("pixelate", "Пикселизация")
        => _size = AddParameter("size", "Размер блока", 1, 64, 8);

    protected override void ApplyCore(RasterImage image)
    {
        int block = (int)Math.Round(_size.Value);
        if (block <= 1) return;

        byte[] px = image.Pixels;
        int w = image.Width, h = image.Height, stride = image.Stride;
        int blockRows = (h + block - 1) / block;

        Parallel.For(0, blockRows, br =>
        {
            int y0 = br * block, y1 = Math.Min(y0 + block, h);
            for (int x0 = 0; x0 < w; x0 += block)
            {
                int x1 = Math.Min(x0 + block, w);
                long b = 0, g = 0, r = 0, a = 0;
                int count = (y1 - y0) * (x1 - x0);

                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i = y * stride + x * 4;
                        b += px[i]; g += px[i + 1]; r += px[i + 2]; a += px[i + 3];
                    }

                byte ab = (byte)(b / count), ag = (byte)(g / count);
                byte ar = (byte)(r / count), aa = (byte)(a / count);

                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i = y * stride + x * 4;
                        px[i] = ab; px[i + 1] = ag; px[i + 2] = ar; px[i + 3] = aa;
                    }
            }
        });
    }
}
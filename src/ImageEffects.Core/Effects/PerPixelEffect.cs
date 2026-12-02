namespace ImageEffects.Core.Effects;

public abstract class PerPixelEffect : EffectBase
{
    protected PerPixelEffect(string id, string displayName) : base(id, displayName) { }

    /// <summary>Вызывается один раз перед обработкой: здесь считаем коэффициенты.</summary>
    protected virtual void Prepare() { }

    protected abstract void ProcessPixel(ref byte b, ref byte g, ref byte r);

    protected override void ApplyCore(RasterImage image)
    {
        Prepare();
        byte[] px = image.Pixels;
        int width = image.Width;
        int stride = image.Stride;

        Parallel.For(0, image.Height, y =>
        {
            int i = y * stride;
            for (int x = 0; x < width; x++, i += 4)
                ProcessPixel(ref px[i], ref px[i + 1], ref px[i + 2]);
        });
    }
}
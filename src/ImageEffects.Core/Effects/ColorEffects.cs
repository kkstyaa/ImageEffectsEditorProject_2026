namespace ImageEffects.Core.Effects;

public sealed class BrightnessEffect : PerPixelEffect
{
    private readonly EffectParameter _amount;
    private double _offset;

    public BrightnessEffect() : base("brightness", "Яркость")
        => _amount = AddParameter("amount", "Значение", -100, 100, 0);

    protected override void Prepare() => _offset = _amount.Value * 2.55;

    protected override void ProcessPixel(ref byte b, ref byte g, ref byte r)
    {
        b = ToByte(b + _offset);
        g = ToByte(g + _offset);
        r = ToByte(r + _offset);
    }
}

public sealed class ContrastEffect : PerPixelEffect
{
    private readonly EffectParameter _amount;
    private double _factor;

    public ContrastEffect() : base("contrast", "Контраст")
        => _amount = AddParameter("amount", "Значение", -100, 100, 0);

    protected override void Prepare()
    {
        double c = _amount.Value * 2.55;
        _factor = 259.0 * (c + 255.0) / (255.0 * (259.0 - c));
    }

    protected override void ProcessPixel(ref byte b, ref byte g, ref byte r)
    {
        b = ToByte(_factor * (b - 128) + 128);
        g = ToByte(_factor * (g - 128) + 128);
        r = ToByte(_factor * (r - 128) + 128);
    }
}

public sealed class SaturationEffect : PerPixelEffect
{
    private readonly EffectParameter _amount;
    private double _s;

    public SaturationEffect() : base("saturation", "Насыщенность")
        => _amount = AddParameter("amount", "Значение", -100, 100, 0);

    protected override void Prepare() => _s = 1.0 + _amount.Value / 100.0;

    protected override void ProcessPixel(ref byte b, ref byte g, ref byte r)
    {
        double gray = 0.299 * r + 0.587 * g + 0.114 * b;
        b = ToByte(gray + (b - gray) * _s);
        g = ToByte(gray + (g - gray) * _s);
        r = ToByte(gray + (r - gray) * _s);
    }
}

public sealed class GrayscaleEffect : PerPixelEffect
{
    private readonly EffectParameter _amount;
    private double _t;

    public GrayscaleEffect() : base("grayscale", "Чёрно-белое")
        => _amount = AddParameter("amount", "Степень", 0, 100, 100);

    protected override void Prepare() => _t = _amount.Value / 100.0;

    protected override void ProcessPixel(ref byte b, ref byte g, ref byte r)
    {
        double gray = 0.299 * r + 0.587 * g + 0.114 * b;
        b = ToByte(b + (gray - b) * _t);
        g = ToByte(g + (gray - g) * _t);
        r = ToByte(r + (gray - r) * _t);
    }
}

public sealed class SepiaEffect : PerPixelEffect
{
    private readonly EffectParameter _amount;
    private double _t;

    public SepiaEffect() : base("sepia", "Сепия")
        => _amount = AddParameter("amount", "Степень", 0, 100, 100);

    protected override void Prepare() => _t = _amount.Value / 100.0;

    protected override void ProcessPixel(ref byte b, ref byte g, ref byte r)
    {
        double tr = 0.393 * r + 0.769 * g + 0.189 * b;
        double tg = 0.349 * r + 0.686 * g + 0.168 * b;
        double tb = 0.272 * r + 0.534 * g + 0.131 * b;
        r = ToByte(r + (tr - r) * _t);
        g = ToByte(g + (tg - g) * _t);
        b = ToByte(b + (tb - b) * _t);
    }
}

public sealed class InvertEffect : PerPixelEffect
{
    private readonly EffectParameter _amount;
    private double _t;

    public InvertEffect() : base("invert", "Инверсия")
        => _amount = AddParameter("amount", "Степень", 0, 100, 100);

    protected override void Prepare() => _t = _amount.Value / 100.0;

    protected override void ProcessPixel(ref byte b, ref byte g, ref byte r)
    {
        b = ToByte(b + (255 - 2 * b) * _t);
        g = ToByte(g + (255 - 2 * g) * _t);
        r = ToByte(r + (255 - 2 * r) * _t);
    }
}
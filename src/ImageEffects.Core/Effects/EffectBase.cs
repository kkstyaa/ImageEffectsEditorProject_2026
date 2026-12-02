namespace ImageEffects.Core.Effects;

public abstract class EffectBase : IEffect
{
    private readonly List<EffectParameter> _parameters = new();
    private bool _isEnabled = true;

    protected EffectBase(string id, string displayName)
    {
        Id = id;
        DisplayName = displayName;
    }

    public string Id { get; }
    public string DisplayName { get; }
    public IReadOnlyList<EffectParameter> Parameters => _parameters;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value) return;
            _isEnabled = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? Changed;

    protected EffectParameter AddParameter(string name, string displayName, double min, double max, double def)
    {
        var p = new EffectParameter(name, displayName, min, max, def);
        p.ValueChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        _parameters.Add(p);
        return p;
    }

    public void Apply(RasterImage image)
    {
        if (IsEnabled) ApplyCore(image);
    }

    protected abstract void ApplyCore(RasterImage image);

    protected static byte ToByte(double v) => v < 0 ? (byte)0 : v > 255 ? (byte)255 : (byte)(v + 0.5);
}
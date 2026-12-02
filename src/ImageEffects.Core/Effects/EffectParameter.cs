namespace ImageEffects.Core.Effects;

/// <summary>Числовой параметр эффекта (то, что в UI будет ползунком).</summary>
public sealed class EffectParameter
{
    private double _value;

    public EffectParameter(string name, string displayName, double min, double max, double defaultValue)
    {
        Name = name;
        DisplayName = displayName;
        Min = min;
        Max = max;
        Default = defaultValue;
        _value = Math.Clamp(defaultValue, min, max);
    }

    public string Name { get; }
    public string DisplayName { get; }
    public double Min { get; }
    public double Max { get; }
    public double Default { get; }

    public double Value
    {
        get => _value;
        set
        {
            double v = Math.Clamp(value, Min, Max);
            if (v == _value) return;
            _value = v;
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ValueChanged;
}
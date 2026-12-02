using ImageEffects.Core.Effects;

namespace ImageEffects.Core.Pipeline;

/// <summary>Упорядоченный список эффектов; порядок = порядок применения.</summary>
public sealed class EffectPipeline
{
    private readonly List<IEffect> _effects = new();

    public IReadOnlyList<IEffect> Effects => _effects;

    /// <summary>Состав, порядок или параметры эффектов изменились.</summary>
    public event EventHandler? Changed;

    public void Add(IEffect effect)
    {
        effect.Changed += OnEffectChanged;
        _effects.Add(effect);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Remove(IEffect effect)
    {
        if (!_effects.Remove(effect)) return false;
        effect.Changed -= OnEffectChanged;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Move(int oldIndex, int newIndex)
    {
        if (oldIndex < 0 || oldIndex >= _effects.Count) throw new ArgumentOutOfRangeException(nameof(oldIndex));
        if (newIndex < 0 || newIndex >= _effects.Count) throw new ArgumentOutOfRangeException(nameof(newIndex));
        if (oldIndex == newIndex) return;

        var item = _effects[oldIndex];
        _effects.RemoveAt(oldIndex);
        _effects.Insert(newIndex, item);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        foreach (var e in _effects) e.Changed -= OnEffectChanged;
        _effects.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Возвращает НОВОЕ изображение; исходное не меняется.</summary>
    public RasterImage Render(RasterImage source)
    {
        var result = source.Clone();
        foreach (var effect in _effects)
            effect.Apply(result);
        return result;
    }

    private void OnEffectChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}
namespace ImageEffects.Core.Effects;

public sealed record EffectInfo(string Id, string DisplayName, Func<IEffect> Create);

public static class EffectFactory
{
    private static readonly Dictionary<string, EffectInfo> _registry = new();

    static EffectFactory()
    {
        Register<BrightnessEffect>();
        Register<ContrastEffect>();
        Register<SaturationEffect>();
        Register<GrayscaleEffect>();
        Register<SepiaEffect>();
        Register<InvertEffect>();
        Register<BlurEffect>();
        Register<SharpenEffect>();
        Register<PixelateEffect>();
    }

    private static void Register<T>() where T : IEffect, new()
    {
        var sample = new T();
        _registry[sample.Id] = new EffectInfo(sample.Id, sample.DisplayName, () => new T());
    }

    public static IReadOnlyCollection<EffectInfo> Available => _registry.Values;

    public static IEffect Create(string id)
        => _registry.TryGetValue(id, out var info)
            ? info.Create()
            : throw new ArgumentException($"Неизвестный эффект: {id}", nameof(id));

    public static bool TryCreate(string id, out IEffect? effect)
    {
        effect = _registry.TryGetValue(id, out var info) ? info.Create() : null;
        return effect != null;
    }
}
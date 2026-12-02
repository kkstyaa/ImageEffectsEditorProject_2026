namespace ImageEffects.Core.Effects;

public interface IEffect
{
    /// <summary>Ключ типа эффекта (используется в JSON и фабрике).</summary>
    string Id { get; }
    string DisplayName { get; }
    bool IsEnabled { get; set; }
    IReadOnlyList<EffectParameter> Parameters { get; }

    /// <summary>Применяет эффект к изображению на месте.</summary>
    void Apply(RasterImage image);

    /// <summary>Вызывается при изменении любого параметра или включении/выключении.</summary>
    event EventHandler? Changed;
}
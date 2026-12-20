using System.Text.Json;
using ImageEffects.Core.Effects;

namespace ImageEffects.Core.Serialization;

public sealed class EffectPresetService
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public async Task SaveAsync(string path, IEnumerable<IEffect> effects, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(effects);
        var preset = new EffectPreset
        {
            Version = 1,
            Effects = effects.Select(effect => new EffectPresetItem
            {
                Id = effect.Id,
                IsEnabled = effect.IsEnabled,
                Parameters = effect.Parameters.ToDictionary(p => p.Name, p => p.Value)
            }).ToList()
        };
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(preset, Options), cancellationToken);
    }

    public async Task<IReadOnlyList<IEffect>> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var json = await File.ReadAllTextAsync(path, cancellationToken);
        var preset = JsonSerializer.Deserialize<EffectPreset>(json, Options)
            ?? throw new InvalidDataException("Файл пресета пуст или содержит некорректные данные.");
        if (preset.Version != 1)
            throw new InvalidDataException($"Неподдерживаемая версия пресета: {preset.Version}.");
        if (preset.Effects is null)
            throw new InvalidDataException("В пресете отсутствует список эффектов.");

        var result = new List<IEffect>();
        foreach (var item in preset.Effects)
        {
            if (item is null)
                throw new InvalidDataException("Пресет содержит пустую запись эффекта.");
            if (string.IsNullOrWhiteSpace(item.Id))
                throw new InvalidDataException("У одного из эффектов не указан идентификатор.");
            if (item.Parameters is null)
                throw new InvalidDataException($"У эффекта «{item.Id}» отсутствует словарь параметров.");
            if (!EffectFactory.TryCreate(item.Id, out var effect) || effect is null)
                throw new InvalidDataException($"Неизвестный тип эффекта: {item.Id}.");

            effect.IsEnabled = item.IsEnabled;
            foreach (var parameter in effect.Parameters)
            {
                if (!item.Parameters.TryGetValue(parameter.Name, out var value))
                    continue;
                if (!double.IsFinite(value))
                    throw new InvalidDataException($"Параметр «{parameter.DisplayName}» эффекта «{item.Id}» содержит недопустимое число.");
                parameter.Value = value;
            }
            result.Add(effect);
        }
        return result;
    }
}

public sealed class EffectPreset
{
    public int Version { get; set; } = 1;
    public List<EffectPresetItem> Effects { get; set; } = [];
}

public sealed class EffectPresetItem
{
    public string Id { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public Dictionary<string, double> Parameters { get; set; } = [];
}

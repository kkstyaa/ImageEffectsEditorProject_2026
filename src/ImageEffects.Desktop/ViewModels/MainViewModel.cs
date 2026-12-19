using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ImageEffects.Core.Effects;
using ImageEffects.Core.Pipeline;
using ImageEffects.Core.Serialization;

namespace ImageEffects.Desktop.ViewModels;

public partial class EffectEntryViewModel : ObservableObject
{
    public EffectEntryViewModel(IEffect effect) => Effect = effect;
    public IEffect Effect { get; }
    public string DisplayName => Effect.DisplayName;
    public IReadOnlyList<EffectParameter> Parameters => Effect.Parameters;

    public bool IsEnabled
    {
        get => Effect.IsEnabled;
        set
        {
            if (Effect.IsEnabled == value) return;
            Effect.IsEnabled = value;
            OnPropertyChanged();
        }
    }
}

public partial class MainViewModel : ViewModelBase
{
    private readonly EffectPipeline _pipeline = new();
    private readonly EffectPresetService _presetService = new();

    public ObservableCollection<EffectEntryViewModel> Effects { get; } = new();
    public IReadOnlyCollection<EffectInfo> AvailableEffects => EffectFactory.Available;

    [ObservableProperty]
    private string? selectedEffectId = "brightness";

    [ObservableProperty]
    private EffectEntryViewModel? selectedEffect;

    [ObservableProperty]
    private string statusMessage = "Добавьте эффект в цепочку или загрузите пресет.";

    private string PresetPath
    {
        get
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ImageEffectsEditor");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "default-preset.json");
        }
    }

    [RelayCommand]
    private void AddEffect()
    {
        if (string.IsNullOrWhiteSpace(SelectedEffectId)) return;
        var effect = EffectFactory.Create(SelectedEffectId);
        _pipeline.Add(effect);
        var entry = new EffectEntryViewModel(effect);
        Effects.Add(entry);
        SelectedEffect = entry;
        StatusMessage = $"Добавлен эффект «{effect.DisplayName}».";
    }

    [RelayCommand]
    private void RemoveEffect()
    {
        if (SelectedEffect is null) return;
        var index = Effects.IndexOf(SelectedEffect);
        _pipeline.Remove(SelectedEffect.Effect);
        Effects.Remove(SelectedEffect);
        SelectedEffect = Effects.Count == 0 ? null : Effects[Math.Clamp(index, 0, Effects.Count - 1)];
        StatusMessage = "Эффект удалён.";
    }

    [RelayCommand]
    private void MoveUp()
    {
        if (SelectedEffect is null) return;
        var index = Effects.IndexOf(SelectedEffect);
        if (index <= 0) return;
        _pipeline.Move(index, index - 1);
        Effects.Move(index, index - 1);
        StatusMessage = "Порядок эффектов изменён.";
    }

    [RelayCommand]
    private void MoveDown()
    {
        if (SelectedEffect is null) return;
        var index = Effects.IndexOf(SelectedEffect);
        if (index < 0 || index >= Effects.Count - 1) return;
        _pipeline.Move(index, index + 1);
        Effects.Move(index, index + 1);
        StatusMessage = "Порядок эффектов изменён.";
    }

    [RelayCommand]
    private async Task SavePresetAsync()
    {
        try
        {
            await _presetService.SaveAsync(PresetPath, _pipeline.Effects);
            StatusMessage = $"Пресет сохранён: {PresetPath}";
        }
        catch (Exception ex) { StatusMessage = $"Ошибка сохранения: {ex.Message}"; }
    }

    [RelayCommand]
    private async Task LoadPresetAsync()
    {
        try
        {
            var loaded = await _presetService.LoadAsync(PresetPath);
            _pipeline.Clear();
            Effects.Clear();
            foreach (var effect in loaded)
            {
                _pipeline.Add(effect);
                Effects.Add(new EffectEntryViewModel(effect));
            }
            SelectedEffect = Effects.FirstOrDefault();
            StatusMessage = $"Загружено эффектов: {Effects.Count}.";
        }
        catch (FileNotFoundException) { StatusMessage = "Файл пресета ещё не создан. Сначала сохраните пресет."; }
        catch (Exception ex) { StatusMessage = $"Ошибка загрузки: {ex.Message}"; }
    }
}

using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using System.IO;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Styling;
using ImageEffects.Desktop.ViewModels;

namespace ImageEffects.Desktop.Views;

public partial class MainWindow : Window
{
    private MainViewModel ViewModel => (MainViewModel)DataContext!;
    private Avalonia.Point _lastPanPoint;
    private bool _isPanning;
    private bool _isSavingOnClose;
    private readonly string? _startupImagePath;
    private bool _fitToWindowActive;
    private bool _isApplyingFit;
    private bool _isLightTheme;

    private string ThemePreferencePath
    {
        get
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ImageEffectsEditor");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "theme.txt");
        }
    }

    public MainWindow() : this(null)
    {
    }

    public MainWindow(string? startupImagePath)
    {
        _startupImagePath = startupImagePath;
        InitializeComponent();
        DataContext = new MainViewModel();
        ApplyTheme(false);
        Opened += async (_, _) =>
        {
            await LoadThemePreferenceAsync();
            if (!string.IsNullOrWhiteSpace(_startupImagePath))
            {
                if (File.Exists(_startupImagePath))
                {
                    try { await ViewModel.OpenImageAsync(_startupImagePath); ApplyFitToViewport(); }
                    catch (Exception ex) { ViewModel.StatusMessage = $"Не удалось открыть изображение из аргумента запуска: {ex.Message}"; }
                }
                else ViewModel.StatusMessage = $"Файл не найден: {_startupImagePath}";
            }
            else
            {
                await ViewModel.RestoreApplicationStateAsync();
                if (ViewModel.PreviewImage is not null) ApplyFitToViewport();
            }
        };
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.ZoomScale) && !_isApplyingFit)
                _fitToWindowActive = false;
        };
        PreviewViewport.SizeChanged += (_, _) =>
        {
            if (_fitToWindowActive) ApplyFitToViewport();
        };
        Closing += async (_, e) =>
        {
            if (_isSavingOnClose) return;

            // Do not block the UI thread while the session is being saved.
            e.Cancel = true;
            await ViewModel.SaveApplicationStateAsync();
            await SaveThemePreferenceAsync();
            _isSavingOnClose = true;
            Close();
        };
        KeyDown += async (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.F1)
            {
                await new Window
                {
                    Title = "Справка",
                    Width = 480,
                    Height = 260,
                    Content = new TextBlock
                    {
                        Text = "Image Effects Editor\n\nОткройте изображение, добавьте эффекты и настройте их параметры.\nСохраните результат или пресет эффектов.\n\nГорячие клавиши: Ctrl+O — открыть, Ctrl+S — экспорт, +/− — масштаб, 0 — вписать, F1 — справка.",
                        Margin = new Avalonia.Thickness(20),
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    }
                }.ShowDialog(this);
                e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.O && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control))
            {
                await OpenImageAsync(); e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.S && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control))
            {
                await SaveImageAsync(); e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.C && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift))
            {
                await CopyImageToClipboardAsync(); e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.Z && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control))
            {
                ViewModel.UndoCommand.Execute(null); e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.Y && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control))
            {
                ViewModel.RedoCommand.Execute(null); e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.D0 || e.Key == Avalonia.Input.Key.NumPad0)
            {
                ApplyFitToViewport(); e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.Add || e.Key == Avalonia.Input.Key.OemPlus)
            {
                ViewModel.ZoomInCommand.Execute(null); e.Handled = true;
            }
            else if (e.Key == Avalonia.Input.Key.Subtract || e.Key == Avalonia.Input.Key.OemMinus)
            {
                ViewModel.ZoomOutCommand.Execute(null); e.Handled = true;
            }
        };
    }

    private static readonly string[] DarkThemeColors =
    {
        "#111827", "#E7EDF5", "#334155", "#F8FAFC", "#475569", "#64748B",
        "#1E293B", "#263447", "#F1F5F9", "#182433", "#2D4056", "#334E70",
        "#FFFFFF", "#202938", "#354255", "#F4F7FB", "#B8C4D4", "#9EACC0",
        "#202C3B", "#35465B", "#A8B6C8", "#3B4D63", "#18212D", "#344154",
        "#3B506A", "#438B70", "#CBD5E1"
    };

    private static readonly string[] LightThemeColors =
    {
        "#F8FAFC", "#1E293B", "#E2E8F0", "#0F172A", "#CBD5E1", "#94A3B8",
        "#E2E8F0", "#FFFFFF", "#0F172A", "#F1F5F9", "#E2E8F0", "#CBD5E1",
        "#0F172A", "#FFFFFF", "#CBD5E1", "#0F172A", "#475569", "#64748B",
        "#FFFFFF", "#CBD5E1", "#64748B", "#E2E8F0", "#F8FAFC", "#CBD5E1",
        "#CBD5E1", "#438B70", "#334155"
    };

    private void ApplyTheme(bool light)
    {
        _isLightTheme = light;
        RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        var palette = light ? LightThemeColors : DarkThemeColors;
        for (var i = 0; i < palette.Length; i++)
            Resources[$"ThemeColor{i}"] = new SolidColorBrush(Color.Parse(palette[i]));
        ThemeToggleButton.Content = light ? "Тёмная тема" : "Светлая тема";
    }

    private async Task LoadThemePreferenceAsync()
    {
        try
        {
            if (File.Exists(ThemePreferencePath))
            {
                var value = (await File.ReadAllTextAsync(ThemePreferencePath)).Trim();
                ApplyTheme(value.Equals("light", StringComparison.OrdinalIgnoreCase));
            }
        }
        catch
        {
            ApplyTheme(false);
        }
    }

    private async Task SaveThemePreferenceAsync()
    {
        try
        {
            await File.WriteAllTextAsync(ThemePreferencePath, _isLightTheme ? "light" : "dark");
        }
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Не удалось сохранить тему: {ex.Message}";
        }
    }

    private void ToggleTheme_Click(object? sender, RoutedEventArgs e)
        => ApplyTheme(!_isLightTheme);

    private void EffectItem_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control && control.DataContext is EffectEntryViewModel effect)
            ViewModel.SelectedEffect = effect;
    }

    private void ParameterSlider_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ViewModel.BeginParameterEdit();
    }

    private void ParameterSlider_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        ViewModel.EndParameterEdit();
    }

    private void PreviewViewport_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ViewModel.ZoomScale <= 1.0 || !e.GetCurrentPoint(PreviewViewport).Properties.IsLeftButtonPressed) return;
        _isPanning = true;
        _lastPanPoint = e.GetPosition(PreviewViewport);
        e.Pointer.Capture(PreviewViewport);
        e.Handled = true;
    }

    private void PreviewViewport_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isPanning) return;
        var current = e.GetPosition(PreviewViewport);
        var delta = current - _lastPanPoint;
        ViewModel.PanOffsetX += delta.X;
        ViewModel.PanOffsetY += delta.Y;
        _lastPanPoint = current;
        e.Handled = true;
    }

    private void PreviewViewport_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isPanning) return;
        _isPanning = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void ApplyFitToViewport()
    {
        if (PreviewViewport.Bounds.Width <= 0 || PreviewViewport.Bounds.Height <= 0) return;
        _isApplyingFit = true;
        try
        {
            ViewModel.FitToViewport(PreviewViewport.Bounds.Width, PreviewViewport.Bounds.Height);
            _fitToWindowActive = true;
        }
        finally { _isApplyingFit = false; }
    }

    private void FitImage_Click(object? sender, RoutedEventArgs e) => ApplyFitToViewport();

    private void ResetZoom_Click(object? sender, RoutedEventArgs e)
    {
        _fitToWindowActive = false;
        ViewModel.ResetZoomCommand.Execute(null);
    }

    private async Task OpenImageAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Открыть изображение",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Изображения") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.tif", "*.tiff", "*.heif", "*.heic" } },
                FilePickerFileTypes.All
            }
        });
        if (files.Count == 0) return;
        try
        {
            await ViewModel.OpenImageAsync(files[0].TryGetLocalPath() ?? files[0].Path.LocalPath);
            ApplyFitToViewport();
        }
        catch (Exception ex) { ViewModel.StatusMessage = $"Не удалось открыть изображение: {ex.Message}"; }
    }

    private async Task CopyImageToClipboardAsync()
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            ViewModel.StatusMessage = "Буфер обмена недоступен на этой платформе.";
            return;
        }
        try
        {
            using var bitmap = ViewModel.CreateRenderedBitmap();
            await clipboard.SetBitmapAsync(bitmap);
            await clipboard.FlushAsync();
            ViewModel.StatusMessage = "Обработанное изображение скопировано в буфер обмена.";
        }
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Не удалось скопировать изображение: {ex.Message}";
        }
    }

    private async Task SaveImageAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт изображения — выберите формат",
            SuggestedFileName = "edited-image",
            DefaultExtension = "png",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("PNG — без потерь, поддерживает прозрачность") { Patterns = new[] { "*.png" } },
                new FilePickerFileType("JPEG — компактный файл") { Patterns = new[] { "*.jpg", "*.jpeg" } },
                new FilePickerFileType("BMP — без сжатия") { Patterns = new[] { "*.bmp" } }
            }
        });
        if (file is null) return;

        try
        {
            var path = file.TryGetLocalPath() ?? file.Path.LocalPath;
            if (string.IsNullOrWhiteSpace(Path.GetExtension(path)))
                path += ".png";
            ViewModel.SaveImage(path);
        }
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Не удалось экспортировать изображение: {ex.Message}";
        }
    }

    private async Task SavePresetAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Сохранить пресет эффектов",
            SuggestedFileName = "my-effects.json",
            DefaultExtension = "json",
            FileTypeChoices = new[] { new FilePickerFileType("JSON-пресет") { Patterns = new[] { "*.json" } } }
        });
        if (file is null) return;
        try
        {
            await ViewModel.SavePresetToAsync(file.TryGetLocalPath() ?? file.Path.LocalPath);
        }
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Не удалось сохранить пресет: {ex.Message}";
        }
    }

    private async Task LoadPresetAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Выберите пресет эффектов",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("JSON-пресеты") { Patterns = new[] { "*.json" } }, FilePickerFileTypes.All }
        });
        if (files.Count == 0) return;
        try
        {
            await ViewModel.LoadPresetFromAsync(files[0].TryGetLocalPath() ?? files[0].Path.LocalPath);
            ViewModel.StatusMessage = $"Пресет загружен. Эффектов: {ViewModel.Effects.Count}.";
        }
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Не удалось загрузить пресет: {ex.Message}";
        }
    }

    private async void SavePreset_Click(object? sender, RoutedEventArgs e) => await SavePresetAsync();
    private async void LoadPreset_Click(object? sender, RoutedEventArgs e) => await LoadPresetAsync();

    private async void SaveSidecar_Click(object? sender, RoutedEventArgs e)
    {
        try { await ViewModel.SaveSidecarAsync(); }
        catch (Exception ex) { ViewModel.StatusMessage = $"Не удалось сохранить параметры: {ex.Message}"; }
    }

    private async void OpenImage_Click(object? sender, RoutedEventArgs e) => await OpenImageAsync();
    private async void SaveImage_Click(object? sender, RoutedEventArgs e) => await SaveImageAsync();
    private async void CopyImage_Click(object? sender, RoutedEventArgs e) => await CopyImageToClipboardAsync();
}

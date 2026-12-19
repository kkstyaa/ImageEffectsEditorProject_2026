using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ImageEffects.Desktop.ViewModels;

namespace ImageEffects.Desktop.Views;

public partial class MainWindow : Window
{
    private MainViewModel ViewModel => (MainViewModel)DataContext!;

    public MainWindow()
    {
        InitializeComponent();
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
                        Text = "Image Effects Editor\n\nОткройте изображение, добавьте эффекты и настройте их параметры.\nСохраните результат или параметры рядом с исходным изображением.\n\nГорячие клавиши: Ctrl+O — открыть, Ctrl+S — экспорт, F1 — справка.",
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
        };
    }

    private async Task OpenImageAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Открыть изображение",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Изображения") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.tif", "*.tiff" } },
                FilePickerFileTypes.All
            }
        });
        if (files.Count == 0) return;
        try { ViewModel.OpenImage(files[0].TryGetLocalPath() ?? files[0].Path.LocalPath); }
        catch (Exception ex) { ViewModel.StatusMessage = $"Не удалось открыть изображение: {ex.Message}"; }
    }

    private async Task SaveImageAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт изображения",
            SuggestedFileName = "edited-image.png",
            DefaultExtension = "png",
            FileTypeChoices = new[] { new FilePickerFileType("PNG") { Patterns = new[] { "*.png" } } }
        });
        if (file is null) return;
        try { ViewModel.SaveImage(file.TryGetLocalPath() ?? file.Path.LocalPath); }
        catch (Exception ex) { ViewModel.StatusMessage = $"Не удалось сохранить изображение: {ex.Message}"; }
    }

    private async void OpenImage_Click(object? sender, RoutedEventArgs e) => await OpenImageAsync();
    private async void SaveImage_Click(object? sender, RoutedEventArgs e) => await SaveImageAsync();
    private void SaveSidecar_Click(object? sender, RoutedEventArgs e)
    {
        try { ViewModel.SaveSidecar(); }
        catch (Exception ex) { ViewModel.StatusMessage = $"Не удалось сохранить параметры: {ex.Message}"; }
    }
}

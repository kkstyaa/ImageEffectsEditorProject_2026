using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Text.Json;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ImageEffects.Core;
using ImageEffects.Core.Effects;
using ImageEffects.Core.Pipeline;
using ImageEffects.Core.Serialization;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdCodecs.Heif;
using IEffect = ImageEffects.Core.Effects.IEffect;
using RasterImage = ImageEffects.Core.RasterImage;
using SdcbPixelFormat = Sdcb.SimdCodecs.Abstractions.PixelFormat;

namespace ImageEffects.Desktop.ViewModels;

public partial class EffectEntryViewModel : ObservableObject
{
    public EffectEntryViewModel(IEffect effect)
    {
        Effect = effect;
        effect.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }
    public event EventHandler? Changed;
    public IEffect Effect { get; }
    public string DisplayName => Effect.DisplayName;
    public IReadOnlyList<EffectParameter> Parameters => Effect.Parameters;
    public bool IsEnabled
    {
        get => Effect.IsEnabled;
        set { if (Effect.IsEnabled == value) return; Effect.IsEnabled = value; OnPropertyChanged(); }
    }
}

public partial class EffectParameterViewModel : ObservableObject
{
    private readonly EffectParameter _parameter;

    public EffectParameterViewModel(EffectParameter parameter)
    {
        _parameter = parameter;
        _parameter.ValueChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Value));
            OnPropertyChanged(nameof(ValueLabel));
        };
    }

    public string DisplayName => _parameter.DisplayName;
    public double Minimum => _parameter.Min;
    public double Maximum => _parameter.Max;

    public double Value
    {
        get => _parameter.Value;
        set
        {
            if (_parameter.Value == value) return;
            _parameter.Value = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ValueLabel));
        }
    }

    public string ValueLabel => Value.ToString("0.##");
}

public partial class MainViewModel : ViewModelBase
{
    static MainViewModel()
    {
        // HEIF/HEIC is an optional codec and must be registered before the first decode.
        ImageCodecs.Register(HeifImageDecoder.Registration);
    }

    private readonly EffectPipeline _pipeline = new();
    private readonly EffectPresetService _presetService = new();
    private RasterImage? _sourceImage;
    private RasterImage? _previewSourceImage;
    private string? _sourcePath;

    private readonly Stack<string> _undoHistory = new();
    private readonly Stack<string> _redoHistory = new();
    private string _historyBaseline = "[]";
    private string? _parameterEditStartState;
    private bool _isParameterEditInProgress;
    private const int HistoryLimit = 50;

    private sealed class EffectState
    {
        public string Id { get; set; } = "";
        public bool IsEnabled { get; set; }
        public Dictionary<string, double> Parameters { get; set; } = new();
    }

    private string CaptureHistoryState() => JsonSerializer.Serialize(_pipeline.Effects.Select(effect =>
        new EffectState
        {
            Id = effect.Id,
            IsEnabled = effect.IsEnabled,
            Parameters = effect.Parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)
        }));

    private void RecordHistoryBeforeChange()
    {
        PushHistory(_undoHistory, _historyBaseline);
        _redoHistory.Clear();
    }

    private static void PushHistory(Stack<string> history, string state)
    {
        history.Push(state);
        if (history.Count <= HistoryLimit) return;
        var retained = history.Take(HistoryLimit).Reverse().ToArray();
        history.Clear();
        foreach (var item in retained) history.Push(item);
    }

    public void BeginParameterEdit()
    {
        if (_isParameterEditInProgress) return;
        _parameterEditStartState = CaptureHistoryState();
        _isParameterEditInProgress = true;
    }

    public void EndParameterEdit()
    {
        if (!_isParameterEditInProgress) return;
        _isParameterEditInProgress = false;

        var before = _parameterEditStartState;
        _parameterEditStartState = null;
        var current = CaptureHistoryState();
        if (before is not null && current != before)
        {
            PushHistory(_undoHistory, before);
            _redoHistory.Clear();
            _historyBaseline = current;
            OnPropertyChanged(nameof(CanUndo));
            OnPropertyChanged(nameof(CanRedo));
        }
    }

    private void OnEffectChanged()
    {
        var current = CaptureHistoryState();
        if (_isParameterEditInProgress)
        {
            _historyBaseline = current;
            RenderPreview();
            return;
        }
        if (current != _historyBaseline)
        {
            PushHistory(_undoHistory, _historyBaseline);
            _redoHistory.Clear();
            _historyBaseline = current;
            OnPropertyChanged(nameof(CanUndo));
            OnPropertyChanged(nameof(CanRedo));
        }
        RenderPreview();
    }

    public bool CanUndo => _undoHistory.Count > 0;
    public bool CanRedo => _redoHistory.Count > 0;

    private void RestoreHistoryState(string state)
    {
        var items = JsonSerializer.Deserialize<List<EffectState>>(state) ?? new();
        _pipeline.Clear();
        Effects.Clear();
        foreach (var item in items)
        {
            var effect = EffectFactory.Create(item.Id);
            effect.IsEnabled = item.IsEnabled;
            foreach (var parameter in effect.Parameters)
                if (item.Parameters.TryGetValue(parameter.Name, out var value)) parameter.Value = value;
            _pipeline.Add(effect);
            var entry = new EffectEntryViewModel(effect);
            entry.Changed += (_, _) => OnEffectChanged();
            Effects.Add(entry);
        }
        SelectedEffect = Effects.FirstOrDefault();
        _historyBaseline = CaptureHistoryState();
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        RenderPreview();
    }

    [RelayCommand]
    private void Undo()
    {
        if (!CanUndo) return;
        PushHistory(_redoHistory, CaptureHistoryState());
        RestoreHistoryState(_undoHistory.Pop());
        StatusMessage = "Последнее действие отменено.";
    }

    [RelayCommand]
    private void Redo()
    {
        if (!CanRedo) return;
        PushHistory(_undoHistory, CaptureHistoryState());
        RestoreHistoryState(_redoHistory.Pop());
        StatusMessage = "Действие повторено.";
    }

    public ObservableCollection<EffectEntryViewModel> Effects { get; } = new();
    public ObservableCollection<EffectParameterViewModel> SelectedEffectParameters { get; } = new();
    public IReadOnlyCollection<EffectInfo> AvailableEffects => EffectFactory.Available;
    public int SelectedEffectIndex
    {
        get => AvailableEffects.ToList().FindIndex(effect => effect.Id == SelectedEffectId);
        set
        {
            var effects = AvailableEffects.ToList();
            if (value >= 0 && value < effects.Count) SelectedEffectId = effects[value].Id;
        }
    }

    [ObservableProperty] private string? selectedEffectId = "brightness";
    [ObservableProperty] private EffectEntryViewModel? selectedEffect;

    partial void OnSelectedEffectChanged(EffectEntryViewModel? value)
    {
        SelectedEffectParameters.Clear();
        if (value is null) return;
        foreach (var parameter in value.Parameters)
            SelectedEffectParameters.Add(new EffectParameterViewModel(parameter));
    }
    [ObservableProperty] private string statusMessage = "Откройте изображение, чтобы начать работу.";
    [ObservableProperty] private Bitmap? previewImage;
    [ObservableProperty] private string imageInfo = "Изображение не загружено";
    [ObservableProperty] private double zoomScale = 1.0;
    [ObservableProperty] private double panOffsetX;
    [ObservableProperty] private double panOffsetY;
    [ObservableProperty] private bool isOriginalPreview;

    public string OriginalPreviewButtonLabel => IsOriginalPreview ? "Показать результат" : "Показать оригинал";

    partial void OnIsOriginalPreviewChanged(bool value)
    {
        OnPropertyChanged(nameof(OriginalPreviewButtonLabel));
        RenderPreview();
    }

    [RelayCommand]
    private void ToggleOriginalPreview() => IsOriginalPreview = !IsOriginalPreview;

    public string ZoomLabel => $"{ZoomScale:P0}";

    partial void OnZoomScaleChanged(double value)
    {
        OnPropertyChanged(nameof(ZoomLabel));
    }

    private const double MinZoomScale = 0.01;
    private const double MaxZoomScale = 16.0;

    [RelayCommand]
    private void ZoomIn() => ZoomScale = Math.Min(MaxZoomScale, Math.Round(ZoomScale + 0.25, 2));

    [RelayCommand]
    private void ZoomOut() => ZoomScale = Math.Max(MinZoomScale, Math.Round(ZoomScale - 0.25, 2));

    // The image is fitted to the viewport by Stretch="Uniform"; ZoomScale magnifies that fitted image.
    [RelayCommand]
    private void ResetZoom() { ZoomScale = 1.0; PanOffsetX = 0; PanOffsetY = 0; }

    public void FitToViewport(double viewportWidth, double viewportHeight)
    {
        if (_previewSourceImage is null || viewportWidth <= 0 || viewportHeight <= 0) return;

        ZoomScale = 1.0;
        PanOffsetX = 0;
        PanOffsetY = 0;
    }

    private string ApplicationStatePath
    {
        get
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ImageEffectsEditor");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "application-state.json");
        }
    }

    private sealed class ApplicationState
    {
        public string? LastImagePath { get; set; }
        public double ZoomScale { get; set; } = 1.0;
    }

    public async Task RestoreApplicationStateAsync()
    {
        try
        {
            if (!File.Exists(ApplicationStatePath)) return;
            var json = await File.ReadAllTextAsync(ApplicationStatePath);
            var state = JsonSerializer.Deserialize<ApplicationState>(json);
            if (state is null || string.IsNullOrWhiteSpace(state.LastImagePath) || !File.Exists(state.LastImagePath))
            {
                StatusMessage = "Предыдущая сессия не найдена. Откройте изображение.";
                return;
            }

            // OpenImageAsync restores only this image's own sidecar settings.
            // Session-wide effect state must not overwrite those settings.
            await OpenImageAsync(state.LastImagePath);
            ZoomScale = Math.Clamp(state.ZoomScale, MinZoomScale, MaxZoomScale);
            StatusMessage = "Предыдущая работа восстановлена.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Не удалось восстановить предыдущую работу: {ex.Message}";
        }
    }

    public async Task SaveApplicationStateAsync()
    {
        try
        {
            // Persist the current image's effect chain to its own sidecar before
            // saving the session pointer. Opening a different image still starts
            // with that image's own sidecar (or an empty chain).
            if (!string.IsNullOrWhiteSpace(_sourcePath))
            {
                var sidecarPath = GetSidecarPath(_sourcePath);
                await _presetService.SaveAsync(sidecarPath, _pipeline.Effects);
            }

            var state = new ApplicationState
            {
                LastImagePath = _sourcePath,
                ZoomScale = ZoomScale
            };

            var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(ApplicationStatePath, json);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Не удалось сохранить состояние приложения: {ex.Message}";
        }
    }

    public async Task OpenImageAsync(string path)
    {
        StatusMessage = "Загрузка изображения…";
        try
        {
            var loadedImages = await Task.Run(() =>
                (Original: LoadRasterImage(path, downscale: false), Preview: LoadRasterImage(path, downscale: true)));

            // Save the image being left before switching the active source. The
            // newly opened image will then load only its own sidecar (if present).
            if (_sourceImage is not null && !string.IsNullOrWhiteSpace(_sourcePath))
            {
                try
                {
                    await _presetService.SaveAsync(GetSidecarPath(_sourcePath), _pipeline.Effects);
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Не удалось сохранить параметры предыдущего изображения: {ex.Message}";
                }
            }

            _sourceImage = loadedImages.Original;
            _previewSourceImage = loadedImages.Preview;
            var loadedImage = loadedImages.Original;
            _undoHistory.Clear(); _redoHistory.Clear(); _historyBaseline = CaptureHistoryState();
            OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo));
            ZoomScale = 1.0;
            PanOffsetX = 0;
            PanOffsetY = 0;
            IsOriginalPreview = false;
            _sourcePath = path;
            ImageInfo = $"{Path.GetFileName(path)} — {loadedImage.Width} × {loadedImage.Height}";

            // Effects belong to the image currently being edited. Never carry the
            // previous image's chain into a newly opened image.
            ClearEffects();
            var sidecarPath = GetSidecarPath(path);
            if (File.Exists(sidecarPath))
            {
                try
                {
                    await LoadPresetFromAsync(sidecarPath);
                    StatusMessage = $"Открыто изображение. Загружены параметры: {Path.GetFileName(sidecarPath)}.";
                }
                catch (Exception ex)
                {
                    ClearEffects();
                    RenderPreview();
                    StatusMessage = $"Изображение открыто без эффектов: не удалось загрузить параметры ({ex.Message}).";
                }
            }
            else
            {
                RenderPreview();
                StatusMessage = $"Открыто изображение без сохранённых эффектов: {Path.GetFileName(path)}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Не удалось загрузить изображение: {ex.Message}";
            throw;
        }
    }

    private const int MaxWorkingImageSide = 2560;

    private static bool IsExtendedImageFormat(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Equals(".tif", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".tiff", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".heif", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".heic", StringComparison.OrdinalIgnoreCase);
    }

    private static Bitmap DecodeWithAvalonia(string path, bool downscale)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return downscale
            ? Bitmap.DecodeToWidth(stream, MaxWorkingImageSide, BitmapInterpolationMode.HighQuality)
            : new Bitmap(stream);
    }

    private static Bitmap DecodeExtendedImage(string path, bool downscale)
    {
        var encodedImage = File.ReadAllBytes(path);
        using var decodedImage = ImageCodecs.Decode(
            encodedImage,
            SdcbPixelFormat.Bgra32,
            new DecodeOptions { ApplyOrientation = true });

        // Convert the decoded pixels to PNG so the existing Avalonia preview and raster pipeline
        // remain unchanged for every supported input format.
        using var pngStream = new MemoryStream();
        ImageCodecs.Encode(
            decodedImage.Pixels,
            decodedImage.Width,
            decodedImage.Height,
            decodedImage.Format,
            ImageFormat.Png,
            pngStream,
            stride: decodedImage.Stride);
        pngStream.Position = 0;

        return downscale
            ? Bitmap.DecodeToWidth(pngStream, MaxWorkingImageSide, BitmapInterpolationMode.HighQuality)
            : new Bitmap(pngStream);
    }

    private static RasterImage LoadRasterImage(string path, bool downscale)
    {
        // Keep a full-resolution raster for export, and decode a separate bounded raster for preview.
        using var decoded = IsExtendedImageFormat(path)
            ? DecodeExtendedImage(path, downscale)
            : DecodeWithAvalonia(path, downscale);

        Bitmap workingBitmap = decoded;
        Bitmap? resizedBitmap = null;
        try
        {
            var decodedSize = decoded.PixelSize;
            var scale = downscale
                ? Math.Min(1.0, (double)MaxWorkingImageSide / Math.Max(decodedSize.Width, decodedSize.Height))
                : 1.0;
            if (scale < 1.0)
            {
                var targetSize = new PixelSize(
                    Math.Max(1, (int)Math.Round(decodedSize.Width * scale)),
                    Math.Max(1, (int)Math.Round(decodedSize.Height * scale)));
                resizedBitmap = decoded.CreateScaledBitmap(targetSize, BitmapInterpolationMode.HighQuality);
                workingBitmap = resizedBitmap;
            }

            var width = workingBitmap.PixelSize.Width;
            var height = workingBitmap.PixelSize.Height;
            var pixels = new byte[checked(width * height * 4)];
            var pinnedPixels = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                workingBitmap.CopyPixels(new Avalonia.PixelRect(0, 0, width, height), pinnedPixels.AddrOfPinnedObject(), pixels.Length, width * 4);
            }
            finally
            {
                pinnedPixels.Free();
            }

            for (var i = 0; i < pixels.Length; i += 4)
            {
                var alpha = pixels[i + 3];
                if (alpha == 0)
                {
                    pixels[i] = pixels[i + 1] = pixels[i + 2] = 0;
                    continue;
                }
                if (alpha == 255) continue;
                pixels[i] = (byte)Math.Min(255, pixels[i] * 255 / alpha);
                pixels[i + 1] = (byte)Math.Min(255, pixels[i + 1] * 255 / alpha);
                pixels[i + 2] = (byte)Math.Min(255, pixels[i + 2] * 255 / alpha);
            }

            return new RasterImage(width, height, pixels);
        }
        finally
        {
            resizedBitmap?.Dispose();
        }
    }

    public Bitmap CreateRenderedBitmap()
    {
        if (_sourceImage is null) throw new InvalidOperationException("Сначала откройте изображение.");
        return CreateBitmap(_pipeline.Render(_sourceImage));
    }

    public void SaveImage(string path)
    {
        if (_sourceImage is null) throw new InvalidOperationException("Сначала откройте изображение.");

        var extension = Path.GetExtension(path).ToLowerInvariant();
        var rendered = _pipeline.Render(_sourceImage);

        switch (extension)
        {
            case ".png":
                using (var bitmap = CreateBitmap(rendered))
                using (var stream = File.Create(path))
                    bitmap.Save(stream, new PngBitmapEncoderOptions());
                break;

            case ".jpg":
            case ".jpeg":
                // JPEG has no alpha channel. Composite transparent pixels over white
                // so transparent areas do not unexpectedly become black.
                var opaque = (byte[])rendered.Pixels.Clone();
                for (var i = 0; i < opaque.Length; i += 4)
                {
                    var alpha = opaque[i + 3];
                    opaque[i] = (byte)((opaque[i] * alpha + 255 * (255 - alpha)) / 255);
                    opaque[i + 1] = (byte)((opaque[i + 1] * alpha + 255 * (255 - alpha)) / 255);
                    opaque[i + 2] = (byte)((opaque[i + 2] * alpha + 255 * (255 - alpha)) / 255);
                    opaque[i + 3] = 255;
                }
                using (var bitmap = CreateBitmap(new RasterImage(rendered.Width, rendered.Height, opaque)))
                using (var stream = File.Create(path))
                    bitmap.Save(stream, new JpegBitmapEncoderOptions { Quality = 95 });
                break;

            case ".bmp":
                // Classic BI_RGB BMP readers do not consistently interpret the
                // fourth byte as alpha, so flatten transparency over white.
                var bmpPixels = (byte[])rendered.Pixels.Clone();
                for (var i = 0; i < bmpPixels.Length; i += 4)
                {
                    var alpha = bmpPixels[i + 3];
                    bmpPixels[i] = (byte)((bmpPixels[i] * alpha + 255 * (255 - alpha)) / 255);
                    bmpPixels[i + 1] = (byte)((bmpPixels[i + 1] * alpha + 255 * (255 - alpha)) / 255);
                    bmpPixels[i + 2] = (byte)((bmpPixels[i + 2] * alpha + 255 * (255 - alpha)) / 255);
                    bmpPixels[i + 3] = 255;
                }
                SaveBitmapFile(path, new RasterImage(rendered.Width, rendered.Height, bmpPixels));
                break;

            default:
                throw new NotSupportedException(
                    $"Формат «{extension}» не поддерживается. Выберите PNG, JPEG или BMP.");
        }

        StatusMessage = $"Результат сохранён ({extension.TrimStart('.').ToUpperInvariant()}): {path}";
    }

    private static void SaveBitmapFile(string path, RasterImage image)
    {
        // Write an uncompressed 32-bit BGRA BMP with a top-down DIB.
        // This keeps the exported pixels in the same order as RasterImage.
        const int fileHeaderSize = 14;
        const int infoHeaderSize = 40;
        var pixelDataSize = checked(image.Width * image.Height * 4);
        var fileSize = checked(fileHeaderSize + infoHeaderSize + pixelDataSize);

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0x4D42); // BM
        writer.Write(fileSize);
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write(fileHeaderSize + infoHeaderSize);

        writer.Write(infoHeaderSize);
        writer.Write(image.Width);
        writer.Write(-image.Height); // top-down rows
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(0); // BI_RGB, uncompressed
        writer.Write(pixelDataSize);
        writer.Write(2835); // 72 DPI
        writer.Write(2835);
        writer.Write(0);
        writer.Write(0);
        writer.Write(image.Pixels);
    }


    private static string GetSidecarPath(string imagePath)
        => Path.Combine(
            Path.GetDirectoryName(imagePath)!,
            Path.GetFileNameWithoutExtension(imagePath) + ".json");

    private void ClearEffects()
    {
        _pipeline.Clear();
        Effects.Clear();
        SelectedEffect = null;
        _parameterEditStartState = null;
        _isParameterEditInProgress = false;
        _undoHistory.Clear();
        _redoHistory.Clear();
        _historyBaseline = CaptureHistoryState();
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    public async Task SaveSidecarAsync()
    {
        if (string.IsNullOrWhiteSpace(_sourcePath))
            throw new InvalidOperationException("Сначала откройте изображение.");

        var sidecarPath = GetSidecarPath(_sourcePath);
        await _presetService.SaveAsync(sidecarPath, _pipeline.Effects);
        StatusMessage = $"Параметры изображения сохранены: {sidecarPath}";
    }

    public async Task LoadPresetFromAsync(string path)
    {
        var loaded = await _presetService.LoadAsync(path);
        _pipeline.Clear();
        Effects.Clear();
        foreach (var effect in loaded) { _pipeline.Add(effect); var entry = new EffectEntryViewModel(effect); entry.Changed += (_, _) => OnEffectChanged(); Effects.Add(entry); }
        SelectedEffect = Effects.FirstOrDefault();
        _historyBaseline = CaptureHistoryState();
        _undoHistory.Clear(); _redoHistory.Clear();
        OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo));
        RenderPreview();
    }

    private static Bitmap CreateBitmap(RasterImage image)
    {
        var bitmap = new WriteableBitmap(new PixelSize(image.Width, image.Height), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, AlphaFormat.Premul);
        var premultiplied = (byte[])image.Pixels.Clone();
        for (var i = 0; i < premultiplied.Length; i += 4)
        {
            var alpha = premultiplied[i + 3];
            premultiplied[i] = (byte)(premultiplied[i] * alpha / 255);
            premultiplied[i + 1] = (byte)(premultiplied[i + 1] * alpha / 255);
            premultiplied[i + 2] = (byte)(premultiplied[i + 2] * alpha / 255);
        }
        using var framebuffer = bitmap.Lock();
        Marshal.Copy(premultiplied, 0, framebuffer.Address, premultiplied.Length);
        return bitmap;
    }

    private int _previewRequestId;

    private async void RenderPreview()
    {
        if (_sourceImage is null) return;

        var requestId = Interlocked.Increment(ref _previewRequestId);
        var source = _previewSourceImage ?? _sourceImage;
        var showOriginal = IsOriginalPreview;
        StatusMessage = "Обновление предпросмотра…";

        try
        {
            // Снимок эффектов создаётся в UI-потоке. Фоновая задача больше
            // не читает изменяемую пользователем цепочку эффектов.
            var effectSnapshot = showOriginal
                ? Array.Empty<IEffect>()
                : _pipeline.Effects.Select(current =>
                {
                    var copy = EffectFactory.Create(current.Id);
                    copy.IsEnabled = current.IsEnabled;
                    foreach (var parameter in copy.Parameters)
                    {
                        var sourceParameter = current.Parameters.FirstOrDefault(p => p.Name == parameter.Name);
                        if (sourceParameter is not null)
                            parameter.Value = sourceParameter.Value;
                    }
                    return copy;
                }).ToArray();

            // Рендерим независимый снимок, чтобы изменение ползунка или списка
            // эффектов не приводило к одновременному чтению и записи одних объектов.
            var rendered = await Task.Run(() =>
            {
                var result = source.Clone();
                foreach (var effect in effectSnapshot)
                    effect.Apply(result);
                return result;
            });

            // Не показываем результат, если пользователь уже запросил новый.
            if (requestId != Volatile.Read(ref _previewRequestId)) return;

            var nextBitmap = CreateBitmap(rendered);
            var previous = PreviewImage;
            PreviewImage = nextBitmap;
            previous?.Dispose();
            StatusMessage = "Предпросмотр обновлён.";
        }
        catch (Exception ex)
        {
            if (requestId == Volatile.Read(ref _previewRequestId))
                StatusMessage = $"Не удалось обновить предпросмотр: {ex.Message}";
        }
    }

    [RelayCommand] private void AddEffect()
    {
        if (string.IsNullOrWhiteSpace(SelectedEffectId)) return;

        // Prevent accidental duplicate effects in the editing chain.
        var existing = Effects.FirstOrDefault(entry =>
            string.Equals(entry.Effect.Id, SelectedEffectId, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            SelectedEffect = existing;
            StatusMessage = $"Эффект «{existing.DisplayName}» уже добавлен.";
            return;
        }

        var effect = EffectFactory.Create(SelectedEffectId);
        RecordHistoryBeforeChange();
        _pipeline.Add(effect);
        var entry = new EffectEntryViewModel(effect);
        entry.Changed += (_, _) => OnEffectChanged();
        Effects.Add(entry);
        SelectedEffect = entry;
        _historyBaseline = CaptureHistoryState();
        OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo));
        RenderPreview();
        StatusMessage = $"Добавлен эффект «{effect.DisplayName}».";
    }

    [RelayCommand] private void RemoveEffect()
    {
        if (SelectedEffect is null) return;
        var index = Effects.IndexOf(SelectedEffect);
        RecordHistoryBeforeChange();
        _pipeline.Remove(SelectedEffect.Effect);
        Effects.Remove(SelectedEffect);
        SelectedEffect = Effects.Count == 0 ? null : Effects[Math.Clamp(index, 0, Effects.Count - 1)];
        _historyBaseline = CaptureHistoryState();
        OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo));
        RenderPreview();
    }

    [RelayCommand] private void MoveUp()
    {
        if (SelectedEffect is null) return;
        var index = Effects.IndexOf(SelectedEffect);
        if (index <= 0) return;
        RecordHistoryBeforeChange();
        _pipeline.Move(index, index - 1); Effects.Move(index, index - 1);
        _historyBaseline = CaptureHistoryState(); OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo)); RenderPreview();
    }

    [RelayCommand] private void MoveDown()
    {
        if (SelectedEffect is null) return;
        var index = Effects.IndexOf(SelectedEffect);
        if (index < 0 || index >= Effects.Count - 1) return;
        RecordHistoryBeforeChange();
        _pipeline.Move(index, index + 1); Effects.Move(index, index + 1);
        _historyBaseline = CaptureHistoryState(); OnPropertyChanged(nameof(CanUndo)); OnPropertyChanged(nameof(CanRedo)); RenderPreview();
    }

    public async Task SavePresetToAsync(string path)
    {
        await _presetService.SaveAsync(path, _pipeline.Effects);
        StatusMessage = $"Пресет сохранён: {path}";
    }
}

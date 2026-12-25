using ImageEffects.Desktop.ViewModels;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdCodecs.Jpeg;

namespace ImageEffects.Tests;

public class ImageFormatTests
{
    private static readonly byte[] Pixels =
    {
        20, 40, 60, 255,  80, 100, 120, 255,
        140, 160, 180, 255, 200, 220, 240, 255
    };

    [Fact]
    public void Png_EncodeDecode_PreservesDimensionsAndPixels()
    {
        using var encoded = new MemoryStream();
        ImageCodecs.Encode(Pixels, 2, 2, PixelFormat.Bgra32, ImageFormat.Png, encoded, stride: 8);

        using var decoded = ImageCodecs.Decode(encoded.ToArray(), PixelFormat.Bgra32);

        Assert.Equal(2, decoded.Width);
        Assert.Equal(2, decoded.Height);
        Assert.Equal(Pixels, decoded.Pixels.ToArray());
    }

    [Theory]
    [InlineData("t.tif")]
    [InlineData("h.heif")]
    public void ExtendedFormats_DecodeFixture_PreservesValidImageDimensions(string fileName)
    {
        // Constructing the view model runs its static codec registration, including HEIF.
        _ = new MainViewModel();

        var path = Path.Combine(AppContext.BaseDirectory, "TestData", fileName);
        Assert.True(File.Exists(path), $"Missing test fixture: {path}");

        using var decoded = ImageCodecs.Decode(
            File.ReadAllBytes(path),
            PixelFormat.Bgra32,
            new DecodeOptions { ApplyOrientation = true });

        Assert.True(decoded.Width > 0);
        Assert.True(decoded.Height > 0);
        Assert.Equal(checked(decoded.Width * decoded.Height * 4), decoded.Pixels.Length);
    }

    [Fact]
    public void Jpeg_EncodeDecode_PreservesDimensionsAndApproximateColors()
    {
        using var encoded = new MemoryStream();
        ImageCodecs.Encode(
            Pixels, 2, 2, PixelFormat.Bgra32, ImageFormat.Jpeg, encoded, stride: 8,
            options: new JpegEncodeOptions { Quality = 95 });

        using var decoded = ImageCodecs.Decode(encoded.ToArray(), PixelFormat.Bgra32);

        Assert.Equal(2, decoded.Width);
        Assert.Equal(2, decoded.Height);
        Assert.Equal(255, decoded.Pixels[3]);
        Assert.NotEmpty(encoded.ToArray());
    }
}

public class MainViewModelInteractionTests
{
    [Fact]
    public void ToggleOriginalPreviewCommand_ChangesPreviewModeAndLabel()
    {
        var viewModel = new MainViewModel();

        Assert.False(viewModel.IsOriginalPreview);
        Assert.Equal("Показать оригинал", viewModel.OriginalPreviewButtonLabel);

        viewModel.ToggleOriginalPreviewCommand.Execute(null);

        Assert.True(viewModel.IsOriginalPreview);
        Assert.Equal("Показать результат", viewModel.OriginalPreviewButtonLabel);
    }

    [Fact]
    public void AddEffectCommand_DoesNotAddTheSameEffectTwice()
    {
        var viewModel = new MainViewModel();

        viewModel.AddEffectCommand.Execute(null);
        var firstEntry = Assert.Single(viewModel.Effects);

        viewModel.AddEffectCommand.Execute(null);

        Assert.Single(viewModel.Effects);
        Assert.Same(firstEntry, viewModel.SelectedEffect);
        Assert.Contains("уже добавлен", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ZoomCommands_RespectDefaultAndResetState()
    {
        var viewModel = new MainViewModel();

        viewModel.ZoomInCommand.Execute(null);
        Assert.Equal(1.25, viewModel.ZoomScale);

        viewModel.ResetZoomCommand.Execute(null);
        Assert.Equal(1.0, viewModel.ZoomScale);
        Assert.Equal(0, viewModel.PanOffsetX);
        Assert.Equal(0, viewModel.PanOffsetY);
    }
}

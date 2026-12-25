using Avalonia.Media.Imaging;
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
        Assert.InRange(Math.Abs(decoded.Pixels[0] - Pixels[0]), 0, 35);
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

namespace ImageEffects.Core;

/// <summary>Растровое изображение в памяти: 8 бит на канал, порядок байт B, G, R, A.</summary>
public sealed class RasterImage
{
    public int Width { get; }
    public int Height { get; }
    public int Stride => checked(Width * 4);
    public byte[] Pixels { get; }

    public RasterImage(int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Ширина должна быть положительной.");
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "Высота должна быть положительной.");
        Width = width;
        Height = height;
        Pixels = new byte[checked(checked(width * height) * 4)];
    }

    public RasterImage(int width, int height, byte[] pixels) : this(width, height)
    {
        if (pixels.Length != Pixels.Length)
            throw new ArgumentException("Неверный размер массива пикселей.", nameof(pixels));
        Array.Copy(pixels, Pixels, pixels.Length);
    }

    public RasterImage Clone() => new(Width, Height, Pixels);
}
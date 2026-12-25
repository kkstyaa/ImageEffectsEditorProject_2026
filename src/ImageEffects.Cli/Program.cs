using ImageEffects.Core;
using ImageEffects.Core.Effects;
using ImageEffects.Core.Pipeline;
using ImageEffects.Core.Serialization;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdCodecs.Heif;
using Sdcb.SimdCodecs.Jpeg;
using RasterImage = ImageEffects.Core.RasterImage;

if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
{
    PrintHelp();
    return;
}

// HEIF is an optional codec because HEVC has separate patent considerations.
ImageCodecs.Register(HeifImageDecoder.Registration);

try
{
    switch (args[0].ToLowerInvariant())
    {
        case "list":
            foreach (var effect in EffectFactory.Available.OrderBy(x => x.DisplayName))
                Console.WriteLine($"{effect.Id,-12} {effect.DisplayName}");
            break;

        case "render":
            if (args.Length < 3)
                throw new ArgumentException("Для render укажите входной и выходной файлы изображения.");

            var input = args[1];
            var output = args[2];
            if (!File.Exists(input))
                throw new FileNotFoundException("Входной файл не найден.", input);

            var pipeline = new EffectPipeline();
            var presetIndex = Array.IndexOf(args, "--preset");
            var effectsIndex = Array.IndexOf(args, "--effects");
            if (presetIndex >= 0)
            {
                if (presetIndex + 1 >= args.Length)
                    throw new ArgumentException("После --preset укажите путь к JSON.");
                foreach (var effect in await new EffectPresetService().LoadAsync(args[presetIndex + 1]))
                    pipeline.Add(effect);
            }
            else if (effectsIndex >= 0)
            {
                if (effectsIndex + 1 >= args.Length)
                    throw new ArgumentException("После --effects укажите ID эффектов через запятую.");
                foreach (var id in args[effectsIndex + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    pipeline.Add(EffectFactory.Create(id));
            }
            else
            {
                throw new ArgumentException("Укажите --effects id1,id2 или --preset файл.json.");
            }

            var source = ReadImage(input);
            var result = pipeline.Render(source);
            WriteImage(output, result);
            Console.WriteLine($"Готово: {output} ({result.Width} × {result.Height}), эффектов: {pipeline.Effects.Count}");
            break;

        default:
            throw new ArgumentException($"Неизвестная команда: {args[0]}");
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Ошибка: {ex.Message}");
    Environment.ExitCode = 1;
}

static void PrintHelp()
{
    Console.WriteLine("ImageEffects CLI");
    Console.WriteLine("  list");
    Console.WriteLine("  render <input> <output.png|output.jpg|output.bmp> --effects brightness,invert");
    Console.WriteLine("  render <input> <output.png|output.jpg|output.bmp> --preset preset.json");
    Console.WriteLine("Вход: PNG, JPEG, BMP, TIFF, HEIF/HEIC и другие форматы, поддерживаемые зарегистрированными кодеками.");
    Console.WriteLine("Выход: PNG, JPEG или BMP. JPEG сохраняется с качеством 95; прозрачность сводится на белый фон.");
}

static RasterImage ReadImage(string path)
{
    var encoded = File.ReadAllBytes(path);
    using var decoded = ImageCodecs.Decode(
        encoded,
        PixelFormat.Bgra32,
        new DecodeOptions { ApplyOrientation = true });

    return new RasterImage(decoded.Width, decoded.Height, decoded.Pixels.ToArray());
}

static void WriteImage(string path, RasterImage image)
{
    var extension = Path.GetExtension(path).ToLowerInvariant();
    switch (extension)
    {
        case ".png":
            using (var stream = File.Create(path))
                ImageCodecs.Encode(image.Pixels, image.Width, image.Height, PixelFormat.Bgra32,
                    ImageFormat.Png, stream, stride: image.Stride);
            break;

        case ".jpg":
        case ".jpeg":
            var opaquePixels = FlattenAlphaOnWhite(image);
            using (var stream = File.Create(path))
                ImageCodecs.Encode(opaquePixels, image.Width, image.Height, PixelFormat.Bgra32,
                    ImageFormat.Jpeg, stream, stride: image.Stride,
                    options: new JpegEncodeOptions { Quality = 95 });
            break;

        case ".bmp":
            WriteBmp(path, FlattenAlphaOnWhite(image), image.Width, image.Height);
            break;

        case ".heif":
        case ".heic":
            throw new NotSupportedException(
                "Экспорт HEIF/HEIC пока не поддерживается: используемый Sdcb.SimdCodecs.Heif предоставляет декодер, но не кодировщик. Сохраните результат в PNG, JPEG или BMP.");

        default:
            throw new NotSupportedException(
                $"Формат «{extension}» не поддерживается для экспорта. Выберите PNG, JPEG или BMP.");
    }
}

static byte[] FlattenAlphaOnWhite(RasterImage image)
{
    var pixels = (byte[])image.Pixels.Clone();
    for (var i = 0; i < pixels.Length; i += 4)
    {
        var alpha = pixels[i + 3];
        pixels[i] = (byte)((pixels[i] * alpha + 255 * (255 - alpha)) / 255);
        pixels[i + 1] = (byte)((pixels[i + 1] * alpha + 255 * (255 - alpha)) / 255);
        pixels[i + 2] = (byte)((pixels[i + 2] * alpha + 255 * (255 - alpha)) / 255);
        pixels[i + 3] = 255;
    }
    return pixels;
}

static void WriteBmp(string path, byte[] pixels, int width, int height)
{
    using var stream = File.Create(path);
    using var writer = new BinaryWriter(stream);
    var rowSize = checked(width * 4);
    var dataSize = checked(rowSize * height);
    writer.Write((ushort)0x4D42);
    writer.Write((uint)(14 + 40 + dataSize));
    writer.Write((ushort)0);
    writer.Write((ushort)0);
    writer.Write((uint)54);
    writer.Write((uint)40);
    writer.Write(width);
    writer.Write(-height);
    writer.Write((ushort)1);
    writer.Write((ushort)32);
    writer.Write((uint)0);
    writer.Write((uint)dataSize);
    writer.Write(2835);
    writer.Write(2835);
    writer.Write((uint)0);
    writer.Write((uint)0);
    writer.Write(pixels);
}

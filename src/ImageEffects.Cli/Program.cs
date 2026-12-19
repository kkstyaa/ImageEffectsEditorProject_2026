using System.Text;
using ImageEffects.Core;
using ImageEffects.Core.Effects;
using ImageEffects.Core.Pipeline;
using ImageEffects.Core.Serialization;

if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
{
    PrintHelp();
    return;
}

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
                throw new ArgumentException("Для render укажите входной и выходной BMP-файлы.");
            var input = args[1];
            var output = args[2];
            if (!File.Exists(input)) throw new FileNotFoundException("Входной файл не найден.", input);

            var pipeline = new EffectPipeline();
            var presetIndex = Array.IndexOf(args, "--preset");
            var effectsIndex = Array.IndexOf(args, "--effects");
            if (presetIndex >= 0)
            {
                if (presetIndex + 1 >= args.Length) throw new ArgumentException("После --preset укажите путь к JSON.");
                foreach (var effect in await new EffectPresetService().LoadAsync(args[presetIndex + 1]))
                    pipeline.Add(effect);
            }
            else if (effectsIndex >= 0)
            {
                if (effectsIndex + 1 >= args.Length) throw new ArgumentException("После --effects укажите ID эффектов через запятую.");
                foreach (var id in args[effectsIndex + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    pipeline.Add(EffectFactory.Create(id));
            }
            else
            {
                throw new ArgumentException("Укажите --effects id1,id2 или --preset файл.json.");
            }

            var source = BmpCodec.Read(input);
            var result = pipeline.Render(source);
            BmpCodec.Write(output, result);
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
    Console.WriteLine("  render <input.bmp> <output.bmp> --effects brightness,invert");
    Console.WriteLine("  render <input.bmp> <output.bmp> --preset preset.json");
    Console.WriteLine("Поддерживаются несжатые BMP 24/32 bit (BI_RGB).");
}

internal static class BmpCodec
{
    public static RasterImage Read(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: false);
        if (reader.ReadUInt16() != 0x4D42) throw new InvalidDataException("Файл не является BMP.");
        _ = reader.ReadUInt32();
        _ = reader.ReadUInt16();
        _ = reader.ReadUInt16();
        var pixelOffset = reader.ReadUInt32();
        var headerSize = reader.ReadUInt32();
        if (headerSize < 40) throw new InvalidDataException("Поддерживается DIB-заголовок BITMAPINFOHEADER или новее.");
        var width = reader.ReadInt32();
        var signedHeight = reader.ReadInt32();
        var planes = reader.ReadUInt16();
        var bits = reader.ReadUInt16();
        var compression = reader.ReadUInt32();
        if (width <= 0 || signedHeight == 0 || signedHeight == int.MinValue)
            throw new InvalidDataException("Некорректные размеры BMP.");
        if (planes != 1 || (bits != 24 && bits != 32) || compression != 0)
            throw new InvalidDataException("Поддерживаются только несжатые BMP 24/32 bit (BI_RGB).");

        var height = Math.Abs(signedHeight);
        var image = new RasterImage(width, height);
        var bytesPerPixel = bits / 8;
        var rowSize = checked(((width * bits + 31) / 32) * 4);
        stream.Position = pixelOffset;
        var row = new byte[rowSize];
        for (var fileY = 0; fileY < height; fileY++)
        {
            stream.ReadExactly(row);
            var y = signedHeight > 0 ? height - 1 - fileY : fileY;
            for (var x = 0; x < width; x++)
            {
                var src = x * bytesPerPixel;
                var dst = y * image.Stride + x * 4;
                image.Pixels[dst] = row[src];
                image.Pixels[dst + 1] = row[src + 1];
                image.Pixels[dst + 2] = row[src + 2];
                image.Pixels[dst + 3] = 255; // BI_RGB does not define a reliable alpha channel.
            }
        }
        return image;
    }

    public static void Write(string path, RasterImage image)
    {
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: false);
        var rowSize = checked(image.Width * 4);
        var dataSize = checked(rowSize * image.Height);
        writer.Write((ushort)0x4D42);
        writer.Write((uint)(14 + 40 + dataSize));
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write((uint)54);
        writer.Write((uint)40);
        writer.Write(image.Width);
        writer.Write(-image.Height);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write((uint)0);
        writer.Write((uint)dataSize);
        writer.Write(2835);
        writer.Write(2835);
        writer.Write((uint)0);
        writer.Write((uint)0);
        writer.Write(image.Pixels);
    }
}

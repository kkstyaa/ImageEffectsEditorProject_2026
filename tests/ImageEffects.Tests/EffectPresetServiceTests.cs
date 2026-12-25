using ImageEffects.Core.Effects;
using ImageEffects.Core.Serialization;

namespace ImageEffects.Tests;

public sealed class EffectPresetServiceTests
{
    [Fact]
    public async Task SaveAndLoad_RestoresOrderEnabledStateAndParameters()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var brightness = new BrightnessEffect { IsEnabled = false };
            brightness.Parameters.Single().Value = 37;
            var service = new EffectPresetService();
            await service.SaveAsync(path, new IEffect[] { brightness, new InvertEffect() });
            var loaded = await service.LoadAsync(path);
            Assert.Equal(new[] { "brightness", "invert" }, loaded.Select(e => e.Id));
            Assert.False(loaded[0].IsEnabled);
            Assert.Equal(37, loaded[0].Parameters.Single().Value);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task Load_RejectsUnsupportedVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            await File.WriteAllTextAsync(path, """{"version":99,"effects":[]}""");
            await Assert.ThrowsAsync<InvalidDataException>(() => new EffectPresetService().LoadAsync(path));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}

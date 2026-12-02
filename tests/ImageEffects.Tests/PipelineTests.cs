using ImageEffects.Core;
using ImageEffects.Core.Effects;
using ImageEffects.Core.Pipeline;
using Xunit;

public class PipelineTests
{
    private static RasterImage Gray(byte v)
    {
        var img = new RasterImage(2, 2);
        for (int i = 0; i < img.Pixels.Length; i += 4)
        { img.Pixels[i] = v; img.Pixels[i + 1] = v; img.Pixels[i + 2] = v; img.Pixels[i + 3] = 255; }
        return img;
    }

    [Fact]
    public void Render_DoesNotModifySource()
    {
        var src = Gray(100);
        var p = new EffectPipeline();
        p.Add(new InvertEffect());
        p.Render(src);
        Assert.Equal(100, src.Pixels[0]);
    }

    [Fact]
    public void Invert_Works()
    {
        var p = new EffectPipeline();
        p.Add(new InvertEffect());
        Assert.Equal(155, p.Render(Gray(100)).Pixels[0]);
    }

    [Fact]
    public void Brightness_ClampsTo255()
    {
        var e = new BrightnessEffect();
        e.Parameters[0].Value = 100;
        var p = new EffectPipeline();
        p.Add(e);
        Assert.Equal(255, p.Render(Gray(200)).Pixels[0]);
    }

    [Fact]
    public void Move_ChangesOrder()
    {
        var p = new EffectPipeline();
        p.Add(new InvertEffect());
        p.Add(new BlurEffect());
        p.Move(0, 1);
        Assert.Equal("blur", p.Effects[0].Id);
    }

    [Fact]
    public void ChangingParameter_RaisesPipelineChanged()
    {
        var e = new BrightnessEffect();
        var p = new EffectPipeline();
        p.Add(e);
        int count = 0;
        p.Changed += (_, _) => count++;
        e.Parameters[0].Value = 50;
        Assert.Equal(1, count);
    }
}
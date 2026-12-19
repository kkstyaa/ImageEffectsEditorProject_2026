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

    [Fact]
    public void DisabledEffect_DoesNotChangeImage()
    {
        var effect = new InvertEffect { IsEnabled = false };
        var pipeline = new EffectPipeline();
        pipeline.Add(effect);

        Assert.Equal(100, pipeline.Render(Gray(100)).Pixels[0]);
    }

    [Fact]
    public void Remove_UnsubscribesEffectChanges()
    {
        var effect = new BrightnessEffect();
        var pipeline = new EffectPipeline();
        pipeline.Add(effect);
        Assert.True(pipeline.Remove(effect));

        var changesAfterRemove = 0;
        pipeline.Changed += (_, _) => changesAfterRemove++;
        effect.Parameters[0].Value = 25;

        Assert.Equal(0, changesAfterRemove);
        Assert.False(pipeline.Remove(effect));
    }

    [Fact]
    public void Clear_RemovesAllEffects()
    {
        var pipeline = new EffectPipeline();
        pipeline.Add(new InvertEffect());
        pipeline.Add(new BlurEffect());

        pipeline.Clear();

        Assert.Empty(pipeline.Effects);
        Assert.Equal(100, pipeline.Render(Gray(100)).Pixels[0]);
    }

    [Fact]
    public void Parameter_ClampsValueToRange()
    {
        var parameter = new EffectParameter("amount", "Amount", 0, 100, 50);

        parameter.Value = 150;
        Assert.Equal(100, parameter.Value);

        parameter.Value = -10;
        Assert.Equal(0, parameter.Value);
    }

    [Fact]
    public void Factory_CreatesRegisteredEffects()
    {
        Assert.Contains(EffectFactory.Available, item => item.Id == "brightness");
        Assert.IsType<InvertEffect>(EffectFactory.Create("invert"));
        Assert.Throws<ArgumentException>(() => EffectFactory.Create("not-an-effect"));
    }

    [Fact]
    public void RasterImage_RejectsNonPositiveDimensions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RasterImage(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RasterImage(1, 0));
    }

    [Fact]
    public void RasterImage_RejectsDimensionsThatOverflowBufferSize()
    {
        Assert.Throws<OverflowException>(() => new RasterImage(int.MaxValue, 2));
    }

}

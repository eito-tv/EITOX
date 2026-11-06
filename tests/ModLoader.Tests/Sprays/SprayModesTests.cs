using ModLoader.Sprays;

namespace ModLoader.Tests.Sprays;

public class SprayModesTests
{
    [Fact]
    public void SafeLimitIsOneKilobyteUnderTheGameLimit()
    {
        Assert.Equal(523_264, SprayBuilder.SafeLimitBytes);
        Assert.Equal(SprayBuilder.GameLimitBytes - 1024, SprayBuilder.SafeLimitBytes);
    }

    [Fact]
    public void StillImageAt512KeepsFullResolutionWithMipmaps()
    {
        var spray = SprayBuilder.BuildForGame("grande", [RgbaImage.Solid(512, 512, 10, 200, 10, 200)], SprayBuilder.AnimationFps);
        Assert.Equal((512, 10, VtfFormat.Dxt5), (spray.Info.Width, spray.Info.MipCount, spray.Info.Format));
        Assert.True(spray.Vtf.Length <= SprayBuilder.SafeLimitBytes);
    }

    [Theory]
    [InlineData(2, false, 512)] // 2 opaque frames fit at 512 with mipmaps (≈ 341 KB)
    [InlineData(3, false, 512)] // 3 at 512 with mipmaps ≈ 512 KB is over 511, without them 384 KB fits
    [InlineData(5, true, 256)]  // 5 transparent frames at 256 with mipmaps ≈ 427 KB
    public void AnimationNeverPassesTheSafeLimit(int frames, bool transparent, int expectedSize)
    {
        var imgs = Enumerable.Range(0, frames).Select(i => RgbaImage.Solid(512, 512, (byte)(i * 40), 0, 0, transparent ? (byte)128 : (byte)255)).ToList();
        var spray = SprayBuilder.BuildForGame("anim", imgs, SprayBuilder.AnimationFps);
        Assert.Equal((expectedSize, frames), (spray.Info.Width, spray.Info.Frames));
        Assert.True(spray.Vtf.Length <= SprayBuilder.SafeLimitBytes);
        Assert.Contains("\"animatedtextureframerate\"\t\"5\"", spray.Vmt, StringComparison.Ordinal);
    }

    [Fact]
    public void LenticularWritesEachDistanceAsItsMipmap()
    {
        var near = RgbaImage.Solid(512, 512, 255, 0, 0);
        var middle = RgbaImage.Solid(256, 256, 0, 255, 0);
        var far = RgbaImage.Solid(128, 128, 0, 0, 255);
        var spray = SprayBuilder.BuildLenticular("lenti", [near, middle, far]);

        Assert.Equal((512, 10, 1), (spray.Info.Width, spray.Info.MipCount, spray.Info.Frames));
        Assert.True(spray.Vtf.Length <= SprayBuilder.SafeLimitBytes);
        Assert.Equal(255, VtfFile.ReadFrames(spray.Vtf, 0)[0].Get(10, 10).R);
        Assert.Equal(255, VtfFile.ReadFrames(spray.Vtf, 1)[0].Get(10, 10).G);
        Assert.Equal(255, VtfFile.ReadFrames(spray.Vtf, 2)[0].Get(10, 10).B);
        // Below the last given level, reductions of it.
        var smaller = VtfFile.ReadFrames(spray.Vtf, 5)[0];
        Assert.Equal((16, 255), (smaller.Width, (int)smaller.Get(3, 3).B));
    }

    [Fact]
    public void LenticularLevelsMustHalve()
    {
        Assert.Throws<ModLoader.Core.ModLoaderException>(() => SprayBuilder.BuildLenticular("x", [RgbaImage.Solid(512, 512, 0, 0, 0), RgbaImage.Solid(128, 128, 0, 0, 0)]));
    }

    [Fact]
    public void LenticularSpraysAreRecognisedWhenRead()
    {
        var lenti = SprayBuilder.BuildLenticular("lenti", [RgbaImage.Solid(256, 256, 255, 255, 0), RgbaImage.Solid(128, 128, 0, 0, 255)]);
        var levels = SprayBuilder.ReadLenticularLevels(lenti.Vtf);
        Assert.NotNull(levels);
        Assert.Equal(2, levels.Count);

        var plain = SprayBuilder.BuildForGame("normal", [RgbaImage.Solid(256, 256, 120, 30, 200)], SprayBuilder.AnimationFps);
        Assert.Null(SprayBuilder.ReadLenticularLevels(plain.Vtf));
    }

    [Fact]
    public void SamplingAtFiveFpsFollowsTheRealTiming()
    {
        // 100 ms, 500 ms, 100 ms, 300 ms = 1 s → ticks at 0, 200, 400, 600, 800 ms.
        Assert.Equal([0, 1, 1, 2, 3], ImageOps.SampleAtRate([100, 500, 100, 300], 5, 50));
    }

    [Fact]
    public void SamplingStopsAtTheMaximum()
    {
        var delays = Enumerable.Repeat(100, 100).ToList(); // 10 s
        Assert.Equal(20, ImageOps.SampleAtRate(delays, 5, 20).Count);
        Assert.Empty(ImageOps.SampleAtRate([], 5, 20));
    }
}

public class SprayLightingTests
{
    [Fact]
    public void NeonByDefaultAndLitWhenAsked()
    {
        var img = RgbaImage.Solid(256, 256, 1, 2, 3);
        Assert.StartsWith("\"UnlitGeneric\"", SprayBuilder.BuildForGame("a", [img], 5).Vmt, StringComparison.Ordinal);
        Assert.StartsWith("\"VertexLitGeneric\"", SprayBuilder.BuildForGame("a", [img], 5, realisticLighting: true).Vmt, StringComparison.Ordinal);
        // The same shared material for the three kinds: only the shader line follows the switch.
        var animated = SprayBuilder.BuildForGame("anim", [img, RgbaImage.Solid(256, 256, 4, 5, 6)], 5, realisticLighting: true);
        Assert.StartsWith("\"VertexLitGeneric\"", animated.Vmt, StringComparison.Ordinal);
        Assert.Contains("animatedtextureframerate", animated.Vmt, StringComparison.Ordinal);
        Assert.StartsWith("\"UnlitGeneric\"", SprayBuilder.BuildForGame("anim", [img, img], 5).Vmt, StringComparison.Ordinal);
        var lenti = SprayBuilder.BuildLenticular("l", [RgbaImage.Solid(256, 256, 9, 9, 9), RgbaImage.Solid(128, 128, 1, 1, 1)], realisticLighting: true);
        Assert.StartsWith("\"VertexLitGeneric\"", lenti.Vmt, StringComparison.Ordinal);
        // Brillo Neón carries "$model" "1" with "$translucent" and "$decal"; the lit one does not.
        var neon = SprayBuilder.BuildForGame("a", [img], 5).Vmt;
        Assert.Contains("\t\"$model\"\t\"1\"", neon, StringComparison.Ordinal);
        Assert.Contains("\t\"$translucent\"\t\"1\"", neon, StringComparison.Ordinal);
        Assert.Contains("\t\"$decal\"\t\"1\"", neon, StringComparison.Ordinal);
        Assert.DoesNotContain("$model", lenti.Vmt, StringComparison.Ordinal);
        Assert.Contains("$model", SprayBuilder.BuildLenticular("n", [RgbaImage.Solid(256, 256, 9, 9, 9), RgbaImage.Solid(128, 128, 1, 1, 1)]).Vmt, StringComparison.Ordinal);
        // The menu preview material does not change.
        Assert.StartsWith("\"UnlitGeneric\"", lenti.UiVmt, StringComparison.Ordinal);
    }
}

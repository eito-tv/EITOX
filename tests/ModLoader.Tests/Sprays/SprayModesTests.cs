using ModLoader.Sprays;

namespace ModLoader.Tests.Sprays;

public class SprayModesTests
{
    [Fact]
    public void SafeLimitIs510KibibytesTwoUnderTheGameLimit()
    {
        Assert.Equal(522_240, SprayBuilder.SafeLimitBytes);
        Assert.Equal(SprayBuilder.GameLimitBytes - 2048, SprayBuilder.SafeLimitBytes);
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
    [InlineData(3, false, 512)] // 3 at 512 with mipmaps is over 510 KB, without them 384 KB fits
    [InlineData(4, false, 508)] // 4 opaque frames: 508 without mipmaps (4 × 512 would need 512 KB)
    [InlineData(5, true, 320)]  // 5 transparent frames: 320 (not 256): any multiple of 4 is allowed
    [InlineData(10, true, 228)] // a GIF of 10 transparent frames still gets 228 px (it used to drop to 128)
    public void AnimationTakesTheLargestSideThatFits(int frames, bool transparent, int expectedSize)
    {
        var imgs = Enumerable.Range(0, frames).Select(i => RgbaImage.Solid(512, 512, (byte)(i * 20), 0, 0, transparent ? (byte)128 : (byte)255)).ToList();
        var spray = SprayBuilder.BuildForGame("anim", imgs, SprayBuilder.AnimationFps);
        Assert.Equal((expectedSize, frames), (spray.Info.Width, spray.Info.Frames));
        Assert.True(spray.Vtf.Length <= SprayBuilder.SafeLimitBytes);
        Assert.Contains("\"animatedtextureframerate\"\t\"5\"", spray.Vmt, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, VtfFormat.Dxt1)]
    [InlineData(1, VtfFormat.Dxt5)]
    [InlineData(3, VtfFormat.Dxt5)]
    [InlineData(7, VtfFormat.Dxt1)]
    [InlineData(10, VtfFormat.Dxt5)]
    [InlineData(25, VtfFormat.Dxt1)]
    public void ThePlanIsTheLargestSideThatFitsAndTheRealFileMatchesIt(int frames, VtfFormat format)
    {
        var plan = SprayBuilder.PlanForGame(frames, format);
        Assert.True(plan.Bytes <= SprayBuilder.SafeLimitBytes);
        Assert.Equal(0, plan.Size % 4);
        Assert.True(!plan.Mipmaps || ImageOps.IsPowerOfTwo(plan.Size));
        if (plan.Size < SprayBuilder.MaxSize)
        {
            // Never smaller than needed: 4 px more no longer fits.
            Assert.True(SprayBuilder.EstimateBytes(plan.Size + 4, false, frames, format) > SprayBuilder.SafeLimitBytes);
        }

        // The size is measured on the file actually written, not only estimated.
        var alpha = format == VtfFormat.Dxt5 ? (byte)200 : (byte)255;
        var imgs = Enumerable.Range(0, frames).Select(i => RgbaImage.Solid(plan.Size, plan.Size, (byte)(i * 9), 40, 90, alpha)).ToList();
        var spray = SprayBuilder.BuildForGame("plan", imgs, SprayBuilder.AnimationFps);
        Assert.Equal(plan.Bytes, spray.Vtf.Length);
        Assert.Equal((plan.Size, plan.Size, format), (spray.Info.Width, spray.Info.Height, spray.Info.Format));
    }

    [Fact]
    public void AStillImageGetsUpToTheFullSideOfTheGame()
    {
        // 1020 × 1020 DXT1 without mipmaps, like the 1020 × 1024 sprays that work in the game.
        var opaque = SprayBuilder.BuildForGame("grande", [RgbaImage.Solid(1024, 1024, 10, 200, 10)], SprayBuilder.AnimationFps);
        Assert.Equal((1020, 1, VtfFormat.Dxt1), (opaque.Info.Width, opaque.Info.MipCount, opaque.Info.Format));
        Assert.True(opaque.Vtf.Length <= SprayBuilder.SafeLimitBytes);

        var transparent = SprayBuilder.BuildForGame("grande", [RgbaImage.Solid(1024, 1024, 10, 200, 10, 100)], SprayBuilder.AnimationFps);
        Assert.Equal((720, VtfFormat.Dxt5), (transparent.Info.Width, transparent.Info.Format));
        Assert.True(transparent.Vtf.Length <= SprayBuilder.SafeLimitBytes);
    }

    [Fact]
    public void ASmallSprayIsNotEnlargedPastItsOwnSize()
    {
        // Frames drawn at 256 (their source had no more detail) stay 256 with mipmaps: nothing is lost, nothing is wasted.
        var spray = SprayBuilder.BuildForGame("chico", [RgbaImage.Solid(256, 256, 1, 2, 3)], SprayBuilder.AnimationFps);
        Assert.Equal((256, 9), (spray.Info.Width, spray.Info.MipCount));
    }

    [Fact]
    public void MipmapsNeedAPowerOfTwoSide()
    {
        Assert.Throws<ModLoader.Core.ModLoaderException>(() => SprayBuilder.Build("x", [RgbaImage.Solid(300, 300, 1, 1, 1)], new SprayOptions { Size = 300, Mipmaps = true }));
        var plain = SprayBuilder.Build("x", [RgbaImage.Solid(300, 300, 1, 1, 1)], new SprayOptions { Size = 300, Mipmaps = false });
        Assert.Equal((300, 1), (plain.Info.Width, plain.Info.MipCount));
        Assert.Throws<ModLoader.Core.ModLoaderException>(() => SprayBuilder.Build("x", [RgbaImage.Solid(30, 30, 1, 1, 1)], new SprayOptions { Size = 30, Mipmaps = false }));
    }

    [Fact]
    public void TheListReadsOnlyTheFirstPictureOfAnAnimatedOne()
    {
        var spray = SprayBuilder.BuildForGame("animado", [RgbaImage.Solid(128, 128, 255, 0, 0), RgbaImage.Solid(128, 128, 0, 255, 0), RgbaImage.Solid(128, 128, 0, 0, 255)], SprayBuilder.AnimationFps);

        Assert.True(spray.Info.Frames > 1);
        Assert.Equal(VtfFile.ReadFrames(spray.Vtf)[0].Pixels, VtfFile.ReadFirst(spray.Vtf).Pixels);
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
    public void EveryKindUsesTheGamesStandardMaterial()
    {
        var img = RgbaImage.Solid(256, 256, 1, 2, 3);
        var still = SprayBuilder.BuildForGame("a", [img], 5);
        var animated = SprayBuilder.BuildForGame("anim", [img, RgbaImage.Solid(256, 256, 4, 5, 6)], 5);
        var lenti = SprayBuilder.BuildLenticular("l", [RgbaImage.Solid(256, 256, 9, 9, 9), RgbaImage.Solid(128, 128, 1, 1, 1)]);
        foreach (var vmt in new[] { still.Vmt, animated.Vmt, lenti.Vmt })
        {
            Assert.StartsWith("\"LightmappedGeneric\"", vmt, StringComparison.Ordinal);
            Assert.Contains("\t\"$translucent\"\t\"1\"", vmt, StringComparison.Ordinal);
            Assert.Contains("\t\"$decal\"\t\"1\"", vmt, StringComparison.Ordinal);
            Assert.DoesNotContain("$model", vmt, StringComparison.Ordinal);
            Assert.DoesNotContain("UnlitGeneric", vmt, StringComparison.Ordinal);
            Assert.DoesNotContain("VertexLitGeneric", vmt, StringComparison.Ordinal);
        }

        Assert.Contains("animatedtextureframerate", animated.Vmt, StringComparison.Ordinal);
        Assert.DoesNotContain("animatedtextureframerate", still.Vmt, StringComparison.Ordinal);
        // The material of the game's spray menu (Opciones → Multijugador) stays as the game writes it.
        Assert.StartsWith("\"UnlitGeneric\"", lenti.UiVmt, StringComparison.Ordinal);
    }
}

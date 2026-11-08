using System.Buffers.Binary;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Sprays;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Sprays;

public class DxtTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SolidColorsRepresentableIn565RoundTripExactly(bool dxt5)
    {
        // 255,0,0 / 0,255,0 / 0,0,255 / 0,0,0 / 255,255,255 are exact in RGB565 expansion.
        foreach (var (r, g, b) in new[] { (255, 0, 0), (0, 255, 0), (0, 0, 255), (0, 0, 0), (255, 255, 255) })
        {
            var img = RgbaImage.Solid(8, 8, (byte)r, (byte)g, (byte)b);
            var back = Dxt.Decompress(Dxt.Compress(img, dxt5), 8, 8, dxt5);
            Assert.Equal(img.Pixels, back.Pixels);
        }
    }

    [Fact]
    public void OneDimensionalGradientHasSmallMaxError()
    {
        // Colinear colours inside each block are exactly what DXT1's 4-entry line palette models.
        var img = new RgbaImage(16, 4);
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                img.Set(x, y, (byte)(x * 16), (byte)(x * 16), (byte)(x * 16), 255);
            }
        }

        var back = Dxt.Decompress(Dxt.Compress(img, false), 16, 4, false);
        var maxErr = img.Pixels.Zip(back.Pixels).Max(p => Math.Abs(p.First - p.Second));
        Assert.True(maxErr <= 12, $"error máximo {maxErr}");
    }

    [Fact]
    public void TwoDimensionalGradientHasBoundedMeanError()
    {
        // Independent R/G ramps inside a block are not colinear; DXT1 is lossy here by design, so bound the mean.
        var img = new RgbaImage(16, 16);
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                img.Set(x, y, (byte)(x * 16), (byte)(y * 16), 128, 255);
            }
        }

        var back = Dxt.Decompress(Dxt.Compress(img, false), 16, 16, false);
        var mean = img.Pixels.Zip(back.Pixels).Average(p => Math.Abs(p.First - p.Second));
        Assert.True(mean <= 10, $"error medio {mean:0.0}");
    }

    [Fact]
    public void Dxt1KeepsHardTransparency()
    {
        var img = RgbaImage.Solid(4, 4, 200, 10, 10);
        img.Set(0, 0, 0, 0, 0, 0);
        var back = Dxt.Decompress(Dxt.Compress(img, false), 4, 4, false);
        Assert.Equal(0, back.Get(0, 0).A);
        Assert.Equal(255, back.Get(3, 3).A);
    }

    [Fact]
    public void Dxt5KeepsSoftAlphaClosely()
    {
        var img = new RgbaImage(4, 4);
        for (var i = 0; i < 16; i++)
        {
            img.Set(i % 4, i / 4, 50, 100, 150, (byte)(i * 17));
        }

        var back = Dxt.Decompress(Dxt.Compress(img, true), 4, 4, true);
        for (var i = 0; i < 16; i++)
        {
            Assert.InRange(Math.Abs(back.Get(i % 4, i / 4).A - (i * 17)), 0, 20);
        }
    }

    [Fact]
    public void HandlesNonMultipleOfFourSizes()
    {
        var img = RgbaImage.Solid(2, 2, 255, 255, 255);
        Assert.Equal(8, Dxt.CompressedSize(2, 2, false));
        Assert.Equal(img.Pixels, Dxt.Decompress(Dxt.Compress(img, false), 2, 2, false).Pixels);
    }
}

public class VtfTests
{
    [Fact]
    public void HeaderMatchesVtf72Layout()
    {
        var vtf = VtfFile.Write([RgbaImage.Solid(64, 32, 255, 0, 0)], VtfFormat.Dxt1, mipmaps: true);
        Assert.Equal("VTF\0"u8.ToArray(), vtf[..4]);
        Assert.Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(4)));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(8)));
        Assert.Equal(80u, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(12)));
        Assert.Equal(0xFFFFFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(57)));
        var info = VtfFile.ReadInfo(vtf);
        Assert.Equal((64, 32, 1, 7, VtfFormat.Dxt1), (info.Width, info.Height, info.Frames, info.MipCount, info.Format));
        // 64x32,32x16,16x8,8x4,4x2,2x1,1x1 → blocks 16*8+8*4+4*2+2*1+1+1+1 = 173 × 8 bytes.
        Assert.Equal(80 + (173 * 8), vtf.Length);
    }

    [Theory]
    [InlineData(VtfFormat.Dxt1)]
    [InlineData(VtfFormat.Dxt5)]
    [InlineData(VtfFormat.Bgra8888)]
    public void AnimatedFramesRoundTrip(VtfFormat format)
    {
        var frames = new[] { RgbaImage.Solid(32, 32, 255, 0, 0), RgbaImage.Solid(32, 32, 0, 0, 255) };
        var back = VtfFile.ReadFrames(VtfFile.Write(frames, format, mipmaps: true));
        Assert.Equal(2, back.Count);
        Assert.Equal(frames[0].Pixels, back[0].Pixels);
        Assert.Equal(frames[1].Pixels, back[1].Pixels);
    }

    [Fact]
    public void NoMipFlagsWhenMipmapsDisabled()
    {
        var info = VtfFile.ReadInfo(VtfFile.Write([RgbaImage.Solid(16, 16, 1, 2, 3)], VtfFormat.Dxt1, mipmaps: false));
        Assert.Equal(1, info.MipCount);
        Assert.True(info.Flags.HasFlag(VtfOptions.NoMip));
        Assert.True(info.Flags.HasFlag(VtfOptions.ClampS));
    }

    [Fact]
    public void RejectsMipmapsOnOtherSidesAndMixedSizes()
    {
        // Without mipmaps any side is fine (the game shows sprays of 1020 × 1024); a mip chain needs powers of two.
        var plain = VtfFile.Write([RgbaImage.Solid(300, 296, 255, 255, 255)], VtfFormat.Dxt1, false);
        Assert.Equal((300, 296, 1), (VtfFile.ReadInfo(plain).Width, VtfFile.ReadInfo(plain).Height, VtfFile.ReadInfo(plain).MipCount));
        Assert.Equal(255, VtfFile.ReadFrames(plain)[0].Get(299, 295).R);
        Assert.Throws<ModLoaderException>(() => VtfFile.Write([RgbaImage.Solid(300, 300, 0, 0, 0)], VtfFormat.Dxt1, true));
        Assert.Throws<ModLoaderException>(() => VtfFile.Write([RgbaImage.Solid(32, 32, 0, 0, 0), RgbaImage.Solid(16, 16, 0, 0, 0)], VtfFormat.Dxt1, false));
    }

    [Fact]
    public void RejectsGarbageAndTruncation()
    {
        Assert.Throws<ModLoaderException>(() => VtfFile.ReadInfo(new byte[100]));
        var vtf = VtfFile.Write([RgbaImage.Solid(32, 32, 0, 0, 0)], VtfFormat.Dxt1, false);
        Assert.Throws<ModLoaderException>(() => VtfFile.ReadFrames(vtf.AsSpan(0, vtf.Length - 10)));
    }
}

public class ImageOpsTests
{
    [Fact]
    public void ContainLetterboxesWithTransparency()
    {
        var wide = RgbaImage.Solid(200, 100, 255, 0, 0);
        var fitted = ImageOps.Fit(wide, 64, 64, FitMode.Contain);
        Assert.Equal(0, fitted.Get(32, 2).A);
        Assert.Equal((255, 0, 0, 255), (fitted.Get(32, 32).R, fitted.Get(32, 32).G, fitted.Get(32, 32).B, fitted.Get(32, 32).A));
    }

    [Fact]
    public void CoverFillsCanvas()
    {
        var fitted = ImageOps.Fit(RgbaImage.Solid(200, 100, 0, 255, 0), 64, 64, FitMode.Cover);
        Assert.All(Enumerable.Range(0, 64), x => Assert.Equal(255, fitted.Get(x, 0).A));
    }

    [Fact]
    public void HalfSizeAveragesWithAlphaWeighting()
    {
        var img = new RgbaImage(2, 2);
        img.Set(0, 0, 255, 0, 0, 255);
        img.Set(1, 0, 0, 0, 255, 0);
        img.Set(0, 1, 255, 0, 0, 255);
        img.Set(1, 1, 0, 0, 255, 0);
        var half = ImageOps.HalfSize(img);
        Assert.Equal((255, 0, 0, 128), (half.Get(0, 0).R, half.Get(0, 0).G, half.Get(0, 0).B, half.Get(0, 0).A));
    }
}


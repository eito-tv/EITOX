using System.Buffers.Binary;
using ModLoader.Sprays;

namespace ModLoader.Tests.Sprays;

/// <summary>Textures of three bytes per pixel, as the game's own flashlight is.</summary>
public class VtfPlainFormatsTests
{
    [Theory]
    [InlineData(VtfFormat.Rgb888)]
    [InlineData(VtfFormat.Bgr888)]
    public void WhatIsWrittenIsReadBack(VtfFormat format)
    {
        var img = new RgbaImage(8, 8);
        for (var i = 0; i < 64; i++)
        {
            img.Set(i % 8, i / 8, (byte)(i * 4), (byte)(255 - i), (byte)(i * 2), 255);
        }

        var vtf = VtfFile.Write([img], format, mipmaps: true, VtfOptions.NoLod);

        Assert.Equal(img.Pixels, VtfFile.ReadFrames(vtf)[0].Pixels);
        Assert.Equal(VtfFile.HeaderBytes + (3 * (64 + 16 + 4 + 1)), vtf.Length);
        Assert.Equal(VtfOptions.ClampS | VtfOptions.ClampT | VtfOptions.NoLod, VtfFile.ReadInfo(vtf).Flags);
    }

    [Fact]
    public void TheOriginalWithResourcesAndASmallImageIsRead()
    {
        // 7.4: header of 96 bytes with two resources, a 4×4 DXT1 thumbnail and one 2×1 level in blue, green and red.
        var data = new byte[96 + 8 + 6];
        "VTF\0"u8.CopyTo(data);
        void U32(int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(at), v);
        U32(4, 7);
        U32(8, 4);
        U32(12, 96);
        data[16] = 2;
        data[18] = 1;
        data[24] = 1;
        U32(52, 3);
        data[56] = 1;
        U32(57, 13);
        (data[61], data[62]) = (4, 4);
        U32(68, 2);
        data[80] = 0x01;
        U32(84, 96);
        data[88] = 0x30;
        U32(92, 104);
        new byte[] { 10, 20, 30, 40, 50, 60 }.CopyTo(data, 104);

        var read = VtfFile.ReadFrames(data)[0];

        Assert.Equal((30, 20, 10, 255), read.Get(0, 0));
        Assert.Equal((60, 50, 40, 255), read.Get(1, 0));
    }
}

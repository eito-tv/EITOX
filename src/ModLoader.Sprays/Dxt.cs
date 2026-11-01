using System.Buffers.Binary;

namespace ModLoader.Sprays;

/// <summary>
/// Block compression (S3TC). DXT1: 8 bytes per 4×4 block, optional 1-bit alpha. DXT5: 16 bytes with
/// interpolated 8-bit alpha. Own implementation using a bounding-box endpoint fit.
/// </summary>
public static class Dxt
{
    public static int BlockCount(int size) => Math.Max(1, (size + 3) / 4);

    public static int CompressedSize(int width, int height, bool dxt5) =>
        BlockCount(width) * BlockCount(height) * (dxt5 ? 16 : 8);

    public static byte[] Compress(RgbaImage img, bool dxt5)
    {
        ArgumentNullException.ThrowIfNull(img);
        var bw = BlockCount(img.Width);
        var bh = BlockCount(img.Height);
        var blockBytes = dxt5 ? 16 : 8;
        var output = new byte[bw * bh * blockBytes];
        var block = new byte[64];
        for (var by = 0; by < bh; by++)
        {
            for (var bx = 0; bx < bw; bx++)
            {
                for (var py = 0; py < 4; py++)
                {
                    for (var px = 0; px < 4; px++)
                    {
                        var x = Math.Min(img.Width - 1, (bx * 4) + px);
                        var y = Math.Min(img.Height - 1, (by * 4) + py);
                        var s = ((y * img.Width) + x) * 4;
                        var d = ((py * 4) + px) * 4;
                        block[d] = img.Pixels[s];
                        block[d + 1] = img.Pixels[s + 1];
                        block[d + 2] = img.Pixels[s + 2];
                        block[d + 3] = img.Pixels[s + 3];
                    }
                }

                var offset = ((by * bw) + bx) * blockBytes;
                if (dxt5)
                {
                    EncodeAlphaBlock(block, output.AsSpan(offset, 8));
                    EncodeColorBlock(block, output.AsSpan(offset + 8, 8), allowTransparent: false);
                }
                else
                {
                    EncodeColorBlock(block, output.AsSpan(offset, 8), allowTransparent: true);
                }
            }
        }

        return output;
    }

    public static RgbaImage Decompress(ReadOnlySpan<byte> data, int width, int height, bool dxt5)
    {
        var img = new RgbaImage(width, height);
        var bw = BlockCount(width);
        var bh = BlockCount(height);
        var blockBytes = dxt5 ? 16 : 8;
        if (data.Length < bw * bh * blockBytes)
        {
            throw new ArgumentException("Datos DXT insuficientes para las dimensiones.", nameof(data));
        }

        Span<byte> alphas = stackalloc byte[16];
        Span<byte> colors = stackalloc byte[16]; // 4 palette entries × RGBA
        for (var by = 0; by < bh; by++)
        {
            for (var bx = 0; bx < bw; bx++)
            {
                var block = data.Slice(((by * bw) + bx) * blockBytes, blockBytes);
                var colorBlock = dxt5 ? block[8..] : block;
                DecodeColorPalette(colorBlock, colors, allowTransparent: !dxt5);
                var indices = BinaryPrimitives.ReadUInt32LittleEndian(colorBlock[4..]);
                if (dxt5)
                {
                    DecodeAlpha(block[..8], alphas);
                }

                for (var i = 0; i < 16; i++)
                {
                    var x = (bx * 4) + (i % 4);
                    var y = (by * 4) + (i / 4);
                    if (x >= width || y >= height)
                    {
                        continue;
                    }

                    var c = (int)((indices >> (2 * i)) & 3) * 4;
                    img.Set(x, y, colors[c], colors[c + 1], colors[c + 2], dxt5 ? alphas[i] : colors[c + 3]);
                }
            }
        }

        return img;
    }

    private static ushort To565(int r, int g, int b) => (ushort)(((r * 31 + 127) / 255 << 11) | ((g * 63 + 127) / 255 << 5) | ((b * 31 + 127) / 255));

    private static (byte R, byte G, byte B) From565(ushort c)
    {
        var r = (c >> 11) & 31;
        var g = (c >> 5) & 63;
        var b = c & 31;
        return ((byte)((r << 3) | (r >> 2)), (byte)((g << 2) | (g >> 4)), (byte)((b << 3) | (b >> 2)));
    }

    private static void EncodeColorBlock(byte[] px, Span<byte> dst, bool allowTransparent)
    {
        var transparent = false;
        int minR = 255, minG = 255, minB = 255, maxR = 0, maxG = 0, maxB = 0;
        for (var i = 0; i < 16; i++)
        {
            if (allowTransparent && px[(i * 4) + 3] < 128)
            {
                transparent = true;
                continue;
            }

            minR = Math.Min(minR, px[i * 4]);
            minG = Math.Min(minG, px[(i * 4) + 1]);
            minB = Math.Min(minB, px[(i * 4) + 2]);
            maxR = Math.Max(maxR, px[i * 4]);
            maxG = Math.Max(maxG, px[(i * 4) + 1]);
            maxB = Math.Max(maxB, px[(i * 4) + 2]);
        }

        if (minR > maxR)
        {
            // Fully transparent block.
            BinaryPrimitives.WriteUInt16LittleEndian(dst, 0);
            BinaryPrimitives.WriteUInt16LittleEndian(dst[2..], 0);
            BinaryPrimitives.WriteUInt32LittleEndian(dst[4..], 0xFFFFFFFF);
            return;
        }

        var c0 = To565(maxR, maxG, maxB);
        var c1 = To565(minR, minG, minB);
        // 4-colour mode needs c0 > c1; 3-colour + transparent mode needs c0 <= c1.
        if (transparent ? c0 > c1 : c0 < c1)
        {
            (c0, c1) = (c1, c0);
        }

        if (!transparent && c0 == c1)
        {
            // Solid block: every index 0 decodes to exactly c0.
            BinaryPrimitives.WriteUInt16LittleEndian(dst, c0);
            BinaryPrimitives.WriteUInt16LittleEndian(dst[2..], c1);
            BinaryPrimitives.WriteUInt32LittleEndian(dst[4..], 0);
            return;
        }

        BinaryPrimitives.WriteUInt16LittleEndian(dst, c0);
        BinaryPrimitives.WriteUInt16LittleEndian(dst[2..], c1);
        Span<byte> palette = stackalloc byte[16];
        WritePalette(c0, c1, palette, threeColor: transparent);

        uint indices = 0;
        for (var i = 0; i < 16; i++)
        {
            int index;
            if (transparent && px[(i * 4) + 3] < 128)
            {
                index = 3;
            }
            else
            {
                var best = int.MaxValue;
                index = 0;
                for (var k = 0; k < (transparent ? 3 : 4); k++)
                {
                    var dr = px[i * 4] - palette[k * 4];
                    var dg = px[(i * 4) + 1] - palette[(k * 4) + 1];
                    var db = px[(i * 4) + 2] - palette[(k * 4) + 2];
                    var d = (dr * dr) + (dg * dg) + (db * db);
                    if (d < best)
                    {
                        best = d;
                        index = k;
                    }
                }
            }

            indices |= (uint)index << (2 * i);
        }

        BinaryPrimitives.WriteUInt32LittleEndian(dst[4..], indices);
    }

    private static void WritePalette(ushort c0, ushort c1, Span<byte> palette, bool threeColor)
    {
        var (r0, g0, b0) = From565(c0);
        var (r1, g1, b1) = From565(c1);
        palette[0] = r0; palette[1] = g0; palette[2] = b0; palette[3] = 255;
        palette[4] = r1; palette[5] = g1; palette[6] = b1; palette[7] = 255;
        if (threeColor)
        {
            palette[8] = (byte)((r0 + r1) / 2); palette[9] = (byte)((g0 + g1) / 2); palette[10] = (byte)((b0 + b1) / 2); palette[11] = 255;
            palette[12] = 0; palette[13] = 0; palette[14] = 0; palette[15] = 0;
        }
        else
        {
            palette[8] = (byte)(((2 * r0) + r1) / 3); palette[9] = (byte)(((2 * g0) + g1) / 3); palette[10] = (byte)(((2 * b0) + b1) / 3); palette[11] = 255;
            palette[12] = (byte)((r0 + (2 * r1)) / 3); palette[13] = (byte)((g0 + (2 * g1)) / 3); palette[14] = (byte)((b0 + (2 * b1)) / 3); palette[15] = 255;
        }
    }

    private static void DecodeColorPalette(ReadOnlySpan<byte> block, Span<byte> palette, bool allowTransparent)
    {
        var c0 = BinaryPrimitives.ReadUInt16LittleEndian(block);
        var c1 = BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
        WritePalette(c0, c1, palette, threeColor: allowTransparent && c0 <= c1);
    }

    private static void EncodeAlphaBlock(byte[] px, Span<byte> dst)
    {
        byte min = 255, max = 0;
        for (var i = 0; i < 16; i++)
        {
            min = Math.Min(min, px[(i * 4) + 3]);
            max = Math.Max(max, px[(i * 4) + 3]);
        }

        dst[0] = max;
        dst[1] = min;
        Span<byte> table = stackalloc byte[8];
        BuildAlphaTable(max, min, table);
        ulong bits = 0;
        for (var i = 0; i < 16; i++)
        {
            var a = px[(i * 4) + 3];
            var best = int.MaxValue;
            var index = 0;
            for (var k = 0; k < 8; k++)
            {
                var d = Math.Abs(a - table[k]);
                if (d < best)
                {
                    best = d;
                    index = k;
                }
            }

            bits |= (ulong)index << (3 * i);
        }

        for (var i = 0; i < 6; i++)
        {
            dst[2 + i] = (byte)(bits >> (8 * i));
        }
    }

    private static void DecodeAlpha(ReadOnlySpan<byte> block, Span<byte> alphas)
    {
        Span<byte> table = stackalloc byte[8];
        BuildAlphaTable(block[0], block[1], table);
        ulong bits = 0;
        for (var i = 0; i < 6; i++)
        {
            bits |= (ulong)block[2 + i] << (8 * i);
        }

        for (var i = 0; i < 16; i++)
        {
            alphas[i] = table[(int)((bits >> (3 * i)) & 7)];
        }
    }

    private static void BuildAlphaTable(byte a0, byte a1, Span<byte> table)
    {
        table[0] = a0;
        table[1] = a1;
        if (a0 > a1)
        {
            for (var i = 1; i < 7; i++)
            {
                table[i + 1] = (byte)((((7 - i) * a0) + (i * a1)) / 7);
            }
        }
        else
        {
            for (var i = 1; i < 5; i++)
            {
                table[i + 1] = (byte)((((5 - i) * a0) + (i * a1)) / 5);
            }

            table[6] = 0;
            table[7] = 255;
        }
    }
}

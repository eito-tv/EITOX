using System.Buffers.Binary;
using ModLoader.Core;

namespace ModLoader.Sprays;

public enum VtfFormat : uint
{
    Rgba8888 = 0,

    /// <summary>Three bytes per pixel, uncompressed: the game's own flashlight is like this.</summary>
    Rgb888 = 2,
    Bgr888 = 3,
    Bgra8888 = 12,
    Dxt1 = 13,
    Dxt5 = 15,
}

[Flags]
public enum VtfOptions : uint
{
    None = 0,
    ClampS = 0x4,
    ClampT = 0x8,
    NoMip = 0x100,
    NoLod = 0x200,
    OneBitAlpha = 0x1000,
    EightBitAlpha = 0x2000,
}

public sealed record VtfInfo(int Width, int Height, int Frames, int MipCount, VtfFormat Format, VtfOptions Flags, int Version);

/// <summary>
/// Valve Texture Format 7.2 (80-byte header, no resource directory). Image data is stored from the smallest
/// mipmap to the largest; within each mip, frame after frame. No low-resolution thumbnail is written.
/// </summary>
public static class VtfFile
{
    private const int HeaderSize = 80;

    /// <summary>Bytes before the image data in files written by <see cref="Write"/>.</summary>
    public const int HeaderBytes = HeaderSize;

    public static int ImageSize(int w, int h, VtfFormat f) => f switch
    {
        VtfFormat.Dxt1 => Dxt.CompressedSize(w, h, dxt5: false),
        VtfFormat.Dxt5 => Dxt.CompressedSize(w, h, dxt5: true),
        VtfFormat.Rgb888 or VtfFormat.Bgr888 => w * h * 3,
        _ => w * h * 4,
    };

    public static byte[] Write(IReadOnlyList<RgbaImage> frames, VtfFormat format, bool mipmaps, VtfOptions extraFlags = VtfOptions.None) =>
        Write(frames, format, mipmaps, extraFlags, mipLevels: null);

    /// <summary>
    /// «Lenticular» spray: one frame whose mipmaps are given images instead of reductions of the top one, so the game
    /// shows <paramref name="levels"/>[0] up close and the next ones from further away. Levels must halve in size
    /// (512, 256, 128…); the mipmaps below the last one are reductions of it.
    /// </summary>
    public static byte[] WriteMipLevels(IReadOnlyList<RgbaImage> levels, VtfFormat format)
    {
        ArgumentNullException.ThrowIfNull(levels);
        if (levels.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "Se necesita al menos una imagen.");
        }

        for (var i = 1; i < levels.Count; i++)
        {
            if (levels[i].Width != Math.Max(1, levels[0].Width >> i) || levels[i].Height != Math.Max(1, levels[0].Height >> i))
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, "Cada nivel debe medir la mitad que el anterior.");
            }
        }

        return Write([levels[0]], format, mipmaps: true, VtfOptions.None, levels);
    }

    private static byte[] Write(IReadOnlyList<RgbaImage> frames, VtfFormat format, bool mipmaps, VtfOptions extraFlags, IReadOnlyList<RgbaImage>? mipLevels)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count is 0 or > ushort.MaxValue)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "Se necesita al menos un fotograma.");
        }

        var w = frames[0].Width;
        var h = frames[0].Height;
        if (frames.Any(f => f.Width != w || f.Height != h))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "Todos los fotogramas deben tener el mismo tamaño.");
        }

        // Any side works in the game without mipmaps (sprays of 1020 × 1024 or 724 × 724 are common); a mip chain halves
        // each level, so it needs powers of two.
        if (mipmaps && (!ImageOps.IsPowerOfTwo(w) || !ImageOps.IsPowerOfTwo(h)))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "Con mipmaps, las dimensiones VTF deben ser potencias de dos.");
        }

        var mipCount = mipmaps ? 1 + (int)Math.Log2(Math.Max(w, h)) : 1;
        var chains = mipLevels is null ? frames.Select(f => BuildMipChain([f], mipCount)).ToList() : [BuildMipChain(mipLevels, mipCount)];

        var flags = extraFlags | VtfOptions.ClampS | VtfOptions.ClampT;
        if (!mipmaps)
        {
            flags |= VtfOptions.NoMip | VtfOptions.NoLod;
        }

        if (format is VtfFormat.Dxt5 or VtfFormat.Bgra8888 or VtfFormat.Rgba8888)
        {
            flags |= VtfOptions.EightBitAlpha;
        }
        else if (chains.Any(c => c.Any(f => f.HasTransparency())))
        {
            flags |= VtfOptions.OneBitAlpha;
        }

        using var ms = new MemoryStream();
        var header = new byte[HeaderSize];
        "VTF\0"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), 7);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(12), HeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(16), (ushort)w);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(18), (ushort)h);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(20), (uint)flags);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(24), (ushort)frames.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(26), 0);
        var (rr, rg, rb) = Reflectivity(frames[0]);
        BinaryPrimitives.WriteSingleLittleEndian(header.AsSpan(32), rr);
        BinaryPrimitives.WriteSingleLittleEndian(header.AsSpan(36), rg);
        BinaryPrimitives.WriteSingleLittleEndian(header.AsSpan(40), rb);
        BinaryPrimitives.WriteSingleLittleEndian(header.AsSpan(48), 1f);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(52), (uint)format);
        header[56] = (byte)mipCount;
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(57), 0xFFFFFFFF); // no low-res image
        header[61] = 0;
        header[62] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(63), 1); // depth
        ms.Write(header);

        for (var mip = mipCount - 1; mip >= 0; mip--)
        {
            foreach (var chain in chains)
            {
                // Invisible pixels take the colour of the visible ones next to them: the game blends neighbouring texels
                // when it scales the spray, and black under the transparency would show as a dark halo around the edges.
                ms.Write(Encode(ImageOps.BleedTransparent(chain[mip]), format));
            }
        }

        return ms.ToArray();
    }

    public static VtfInfo ReadInfo(ReadOnlySpan<byte> data)
    {
        if (data.Length < 64 || !data[..4].SequenceEqual("VTF\0"u8))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No es un archivo VTF.");
        }

        var major = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        var minor = BinaryPrimitives.ReadUInt32LittleEndian(data[8..]);
        if (major != 7 || minor > 5)
        {
            throw new ModLoaderException(ErrorCode.Unsupported, $"Versión VTF {major}.{minor} no soportada.");
        }

        return new VtfInfo(
            BinaryPrimitives.ReadUInt16LittleEndian(data[16..]),
            BinaryPrimitives.ReadUInt16LittleEndian(data[18..]),
            BinaryPrimitives.ReadUInt16LittleEndian(data[24..]),
            data[56],
            (VtfFormat)BinaryPrimitives.ReadUInt32LittleEndian(data[52..]),
            (VtfOptions)BinaryPrimitives.ReadUInt32LittleEndian(data[20..]),
            (int)minor);
    }

    /// <summary>
    /// Decodes every frame at mipmap <paramref name="mip"/> (0 = full size; clamped to the smallest one present).
    /// VTF 7.0–7.5; on 7.3+ through the image entry of the resource directory.
    /// </summary>
    public static IReadOnlyList<RgbaImage> ReadFrames(ReadOnlySpan<byte> data, int mip = 0) => ReadFrames(data, mip, int.MaxValue);

    /// <summary>Only the first picture, for a list: the others of an animated one are not even decoded.</summary>
    public static RgbaImage ReadFirst(ReadOnlySpan<byte> data) => ReadFrames(data, 0, 1)[0];

    private static List<RgbaImage> ReadFrames(ReadOnlySpan<byte> data, int mip, int most)
    {
        var info = ReadInfo(data);
        mip = Math.Clamp(mip, 0, Math.Max(0, info.MipCount - 1));
        var offset = info.Version >= 3 ? ImageResourceOffset(data) : AfterLowResImage(data);
        for (var m = info.MipCount - 1; m > mip; m--)
        {
            offset += ImageSize(Math.Max(1, info.Width >> m), Math.Max(1, info.Height >> m), info.Format) * info.Frames;
        }

        var w = Math.Max(1, info.Width >> mip);
        var h = Math.Max(1, info.Height >> mip);
        var size = ImageSize(w, h, info.Format);
        if (offset + (size * info.Frames) > data.Length)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "VTF truncado.");
        }

        var frames = new List<RgbaImage>();
        for (var f = 0; f < Math.Min(info.Frames, most); f++)
        {
            frames.Add(Decode(data.Slice(offset + (f * size), size), w, h, info.Format));
        }

        return frames;
    }

    private static int AfterLowResImage(ReadOnlySpan<byte> data)
    {
        var headerSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(data[12..]);
        var lowFormat = BinaryPrimitives.ReadUInt32LittleEndian(data[57..]);
        // Tools often declare a 0×0 low-res image (it then takes no bytes).
        var hasLowRes = lowFormat != 0xFFFFFFFF && data[61] > 0 && data[62] > 0;
        return headerSize + (hasLowRes ? ImageSize(data[61], data[62], (VtfFormat)lowFormat) : 0);
    }

    /// <summary>7.3+: the resource directory (8-byte entries after the 80-byte header) points at the high-resolution data (tag 0x30).</summary>
    private static int ImageResourceOffset(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "VTF truncado.");
        }

        var count = BinaryPrimitives.ReadUInt32LittleEndian(data[68..]);
        for (var i = 0; i < count && HeaderSize + (i * 8) + 8 <= data.Length; i++)
        {
            var entry = data.Slice(HeaderSize + (i * 8), 8);
            if (entry[0] == 0x30 && entry[1] == 0 && entry[2] == 0)
            {
                return (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]);
            }
        }

        throw new ModLoaderException(ErrorCode.InvalidFormat, "El VTF no tiene datos de imagen.");
    }

    private static List<RgbaImage> BuildMipChain(IReadOnlyList<RgbaImage> given, int count)
    {
        var chain = given.Take(count).ToList();
        while (chain.Count < count)
        {
            chain.Add(ImageOps.HalfSize(chain[^1]));
        }

        return chain;
    }

    private static byte[] Encode(RgbaImage img, VtfFormat format)
    {
        switch (format)
        {
            case VtfFormat.Dxt1:
                return Dxt.Compress(img, dxt5: false);
            case VtfFormat.Dxt5:
                return Dxt.Compress(img, dxt5: true);
            case VtfFormat.Bgra8888:
                var bgra = (byte[])img.Pixels.Clone();
                for (var i = 0; i < bgra.Length; i += 4)
                {
                    (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
                }

                return bgra;
            case VtfFormat.Rgb888 or VtfFormat.Bgr888:
                var (red, blue) = format is VtfFormat.Rgb888 ? (0, 2) : (2, 0);
                var plain = new byte[img.Width * img.Height * 3];
                for (int i = 0, o = 0; o < plain.Length; i += 4, o += 3)
                {
                    plain[o + red] = img.Pixels[i];
                    plain[o + 1] = img.Pixels[i + 1];
                    plain[o + blue] = img.Pixels[i + 2];
                }

                return plain;
            default:
                return (byte[])img.Pixels.Clone();
        }
    }

    private static RgbaImage Decode(ReadOnlySpan<byte> data, int w, int h, VtfFormat format)
    {
        switch (format)
        {
            case VtfFormat.Dxt1:
                return Dxt.Decompress(data, w, h, dxt5: false);
            case VtfFormat.Dxt5:
                return Dxt.Decompress(data, w, h, dxt5: true);
            case VtfFormat.Bgra8888:
                var px = data.ToArray();
                for (var i = 0; i < px.Length; i += 4)
                {
                    (px[i], px[i + 2]) = (px[i + 2], px[i]);
                }

                return new RgbaImage(w, h, px);
            case VtfFormat.Rgba8888:
                return new RgbaImage(w, h, data.ToArray());
            case VtfFormat.Rgb888 or VtfFormat.Bgr888:
                var (red, blue) = format is VtfFormat.Rgb888 ? (0, 2) : (2, 0);
                var img = new RgbaImage(w, h);
                for (int i = 0, o = 0; o < data.Length; i += 4, o += 3)
                {
                    img.Pixels[i] = data[o + red];
                    img.Pixels[i + 1] = data[o + 1];
                    img.Pixels[i + 2] = data[o + blue];
                    img.Pixels[i + 3] = 255;
                }

                return img;
            default:
                throw new ModLoaderException(ErrorCode.Unsupported, $"Formato VTF {format} no soportado.");
        }
    }

    private static (float R, float G, float B) Reflectivity(RgbaImage img)
    {
        double r = 0, g = 0, b = 0;
        var n = img.Width * img.Height;
        for (var i = 0; i < img.Pixels.Length; i += 4)
        {
            r += img.Pixels[i];
            g += img.Pixels[i + 1];
            b += img.Pixels[i + 2];
        }

        return ((float)(r / n / 255), (float)(g / n / 255), (float)(b / n / 255));
    }
}

namespace ModLoader.Vpk;

/// <summary>
/// Standard CRC-32 (IEEE 802.3, reflected, poly 0xEDB88320) as used by VPK entries. Backed by
/// <see cref="System.IO.Hashing.Crc32"/>, which uses the processor's vector instructions: it checksums several GB/s instead of
/// the ~400 MB/s of a byte-at-a-time table, and the package merge runs it twice over every byte (write and verify).
/// </summary>
public sealed class Crc32
{
    private readonly System.IO.Hashing.Crc32 _inner = new();

    public uint Value => _inner.GetCurrentHashAsUInt32();

    public void Append(ReadOnlySpan<byte> data) => _inner.Append(data);

    public static uint Compute(ReadOnlySpan<byte> data) => System.IO.Hashing.Crc32.HashToUInt32(data);
}

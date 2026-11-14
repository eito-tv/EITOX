using System.Buffers.Binary;
using System.Text;
using ModLoader.Core;

namespace ModLoader.Vpk;

/// <summary>A file to place in a new VPK, with a known length and a way to stream its bytes.</summary>
public sealed record VpkSourceFile(string Path, long Length, Action<Stream, Crc32> CopyTo)
{
    public static VpkSourceFile FromBytes(string path, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new(path, data.Length, (s, crc) =>
        {
            crc.Append(data);
            s.Write(data);
        });
    }

    public static VpkSourceFile FromArchive(VpkArchive archive, VpkEntry entry)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(entry);
        return new(entry.Path, entry.TotalLength, (s, crc) => archive.CopyEntryTo(entry, s, crc));
    }
}

/// <summary>
/// Writes a single-file VPK v1 (all data embedded after the tree, archive index 0x7FFF, no preload).
/// The tree is written first with zero CRCs, data is streamed while hashing, then the tree is rewritten.
/// </summary>
public static class VpkWriter
{
    /// <param name="progress">Bytes of file data written so far (the total is the sum of the sources' lengths).</param>
    public static void Write(string outputPath, IReadOnlyCollection<VpkSourceFile> files, IProgress<long>? progress = null) =>
        AtomicFile.Write(outputPath, stream => Write(stream, files, progress));

    /// <param name="progress">Bytes of file data written so far (the total is the sum of the sources' lengths).</param>
    public static void Write(Stream output, IReadOnlyCollection<VpkSourceFile> files, IProgress<long>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(files);
        var ordered = new List<(string Ext, string Dir, string Name, VpkSourceFile File)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            var norm = VpkArchive.Normalize(f.Path);
            if (!PathGuard.IsSafeRelativeEntry(norm) || !seen.Add(norm))
            {
                throw new ModLoaderException(ErrorCode.InvalidPath, $"Ruta de archivo VPK inválida o duplicada: '{f.Path}'.");
            }

            if (f.Length > uint.MaxValue)
            {
                throw new ModLoaderException(ErrorCode.Unsupported, $"'{f.Path}' supera 4 GB.");
            }

            var dirPart = Path.GetDirectoryName(norm)?.Replace('\\', '/');
            var ext = Path.GetExtension(norm).TrimStart('.');
            var name = Path.GetFileNameWithoutExtension(norm);
            ordered.Add((ext.Length == 0 ? " " : ext, string.IsNullOrEmpty(dirPart) ? " " : dirPart, name, f));
        }

        ordered.Sort((a, b) =>
        {
            var c = string.CompareOrdinal(a.Ext, b.Ext);
            if (c == 0)
            {
                c = string.CompareOrdinal(a.Dir, b.Dir);
            }

            return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
        });

        // Pass 1: build the tree with offsets; remember where each CRC lives so it can be patched.
        using var tree = new MemoryStream();
        var crcPositions = new long[ordered.Count];
        long dataOffset = 0;
        var entry = new byte[18];
        for (var i = 0; i < ordered.Count;)
        {
            var ext = ordered[i].Ext;
            WriteString(tree, ext);
            while (i < ordered.Count && ordered[i].Ext == ext)
            {
                var dir = ordered[i].Dir;
                WriteString(tree, dir);
                while (i < ordered.Count && ordered[i].Ext == ext && ordered[i].Dir == dir)
                {
                    var item = ordered[i];
                    WriteString(tree, item.Name);
                    crcPositions[i] = tree.Position;
                    BinaryPrimitives.WriteUInt32LittleEndian(entry, 0);
                    BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), 0);
                    BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(6), VpkEntry.DirArchiveIndex);
                    BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(8), checked((uint)dataOffset));
                    BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(12), (uint)item.File.Length);
                    BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(16), 0xFFFF);
                    tree.Write(entry);
                    dataOffset += item.File.Length;
                    i++;
                }

                tree.WriteByte(0);
            }

            tree.WriteByte(0);
        }

        tree.WriteByte(0);
        var treeBytes = tree.ToArray();

        Span<byte> header = stackalloc byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(header, VpkArchive.Signature);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], 1);
        BinaryPrimitives.WriteUInt32LittleEndian(header[8..], (uint)treeBytes.Length);
        var start = output.Position;
        output.Write(header);
        output.Write(treeBytes);

        // Pass 2: stream data, hashing as we go, and verify each source produced exactly its declared length.
        long written = 0;
        for (var i = 0; i < ordered.Count; i++)
        {
            var before = output.Position;
            var crc = new Crc32();
            ordered[i].File.CopyTo(output, crc);
            if (output.Position - before != ordered[i].File.Length)
            {
                throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"'{ordered[i].File.Path}' no coincide con su tamaño declarado.");
            }

            BinaryPrimitives.WriteUInt32LittleEndian(treeBytes.AsSpan((int)crcPositions[i]), crc.Value);
            written += ordered[i].File.Length;
            progress?.Report(written);
        }

        var end = output.Position;
        output.Seek(start + 12, SeekOrigin.Begin);
        output.Write(treeBytes);
        output.Seek(end, SeekOrigin.Begin);
    }

    private static void WriteString(Stream s, string value)
    {
        s.Write(Encoding.UTF8.GetBytes(value));
        s.WriteByte(0);
    }
}

using System.Buffers.Binary;
using System.Text;
using ModLoader.Core;

namespace ModLoader.Vpk;

/// <summary>One file inside a VPK directory tree.</summary>
public sealed record VpkEntry(
    string Path,
    uint Crc,
    ushort PreloadLength,
    long PreloadOffset,
    ushort ArchiveIndex,
    uint EntryOffset,
    uint EntryLength)
{
    public const ushort DirArchiveIndex = 0x7FFF;

    public long TotalLength => PreloadLength + (long)EntryLength;
    public bool IsInDirFile => ArchiveIndex == DirArchiveIndex;
    public string Extension => System.IO.Path.GetExtension(Path).TrimStart('.');
}

/// <summary>
/// Read-only VPK v1/v2 reader (Valve "VPK" format: header, extension/path/name tree, embedded or split data).
/// Paths are normalised to lower case with forward slashes, as the engine treats them case-insensitively.
/// </summary>
public sealed class VpkArchive
{
    public const uint Signature = 0x55AA1234;
    private const int MaxTreeSize = 64 * 1024 * 1024;
    private const int MaxEntries = 500_000;

    private readonly Dictionary<string, VpkEntry> _byPath;

    private VpkArchive(string path, int version, long dataStart, long fileLength, List<VpkEntry> entries)
    {
        FilePath = path;
        Version = version;
        DataStart = dataStart;
        FileLength = fileLength;
        Entries = entries;
        _byPath = new Dictionary<string, VpkEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in entries)
        {
            _byPath.TryAdd(e.Path, e);
        }
    }

    public string FilePath { get; }
    public int Version { get; }

    /// <summary>Offset where embedded (archive index 0x7FFF) data begins: header + tree.</summary>
    public long DataStart { get; }
    public long FileLength { get; }
    public IReadOnlyList<VpkEntry> Entries { get; }

    public VpkEntry? Find(string path) => _byPath.GetValueOrDefault(Normalize(path));

    public static string Normalize(string path) => path.Replace('\\', '/').Trim('/').ToLowerInvariant();

    public static VpkArchive Open(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var header = new byte[28];
        if (fs.Read(header, 0, 12) != 12)
        {
            throw Invalid(path, "archivo demasiado pequeño para una cabecera VPK");
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != Signature)
        {
            throw Invalid(path, "firma VPK incorrecta");
        }

        var version = (int)BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
        var treeSize = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
        int headerSize;
        if (version == 1)
        {
            headerSize = 12;
        }
        else if (version == 2)
        {
            if (fs.Read(header, 12, 16) != 16)
            {
                throw Invalid(path, "cabecera v2 truncada");
            }

            headerSize = 28;
        }
        else
        {
            throw new ModLoaderException(ErrorCode.Unsupported, $"Versión VPK {version} no soportada en '{path}'.");
        }

        if (treeSize == 0 || treeSize > MaxTreeSize || headerSize + (long)treeSize > fs.Length)
        {
            throw Invalid(path, "tamaño del árbol fuera de rango");
        }

        var tree = new byte[treeSize];
        fs.ReadExactly(tree);
        var entries = ParseTree(path, tree, headerSize);
        return new VpkArchive(path, version, headerSize + (long)treeSize, fs.Length, entries);
    }

    private static List<VpkEntry> ParseTree(string path, byte[] tree, int headerSize)
    {
        var entries = new List<VpkEntry>();
        var pos = 0;
        while (true)
        {
            var ext = ReadString(path, tree, ref pos);
            if (ext.Length == 0)
            {
                break;
            }

            while (true)
            {
                var dir = ReadString(path, tree, ref pos);
                if (dir.Length == 0)
                {
                    break;
                }

                while (true)
                {
                    var name = ReadString(path, tree, ref pos);
                    if (name.Length == 0)
                    {
                        break;
                    }

                    if (pos + 18 > tree.Length)
                    {
                        throw Invalid(path, "entrada del árbol truncada");
                    }

                    var span = tree.AsSpan(pos);
                    var crc = BinaryPrimitives.ReadUInt32LittleEndian(span);
                    var preload = BinaryPrimitives.ReadUInt16LittleEndian(span[4..]);
                    var archive = BinaryPrimitives.ReadUInt16LittleEndian(span[6..]);
                    var offset = BinaryPrimitives.ReadUInt32LittleEndian(span[8..]);
                    var length = BinaryPrimitives.ReadUInt32LittleEndian(span[12..]);
                    var terminator = BinaryPrimitives.ReadUInt16LittleEndian(span[16..]);
                    if (terminator != 0xFFFF)
                    {
                        throw Invalid(path, "terminador de entrada incorrecto");
                    }

                    pos += 18;
                    var preloadOffset = headerSize + (long)pos;
                    pos += preload;
                    if (pos > tree.Length)
                    {
                        throw Invalid(path, "datos de precarga fuera del árbol");
                    }

                    var full = (dir == " " ? string.Empty : dir + "/") + name + (ext == " " ? string.Empty : "." + ext);
                    entries.Add(new VpkEntry(Normalize(full), crc, preload, preloadOffset, archive, offset, length));
                    if (entries.Count > MaxEntries)
                    {
                        throw Invalid(path, "demasiadas entradas");
                    }
                }
            }
        }

        return entries;
    }

    private static string ReadString(string path, byte[] tree, ref int pos)
    {
        var end = Array.IndexOf(tree, (byte)0, pos);
        if (end < 0)
        {
            throw Invalid(path, "cadena sin terminar en el árbol");
        }

        var s = Encoding.UTF8.GetString(tree, pos, end - pos);
        pos = end + 1;
        return s;
    }

    /// <summary>Path of the split archive file holding entries with the given index (pak01_dir.vpk → pak01_003.vpk).</summary>
    public string GetArchivePath(ushort archiveIndex)
    {
        if (archiveIndex == VpkEntry.DirArchiveIndex)
        {
            return FilePath;
        }

        var name = System.IO.Path.GetFileNameWithoutExtension(FilePath);
        var stem = name.EndsWith("_dir", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
        return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(FilePath)!, $"{stem}_{archiveIndex:D3}.vpk");
    }

    /// <summary>Cap for text entries read whole: addoninfo.txt, missions, scripts (H-7).</summary>
    public const int MaxTextBytes = 1024 * 1024;

    /// <summary>Cap for images read whole: addonimage.jpg/png (H-7).</summary>
    public const int MaxImageBytes = 16 * 1024 * 1024;

    /// <summary>
    /// Reads a whole entry into memory. The limit is required: the size comes from the VPK itself, so a damaged or hostile
    /// addon could otherwise make EITOX reserve ~4 GB (H-7). Over <paramref name="maxBytes"/> it throws before allocating.
    /// </summary>
    public byte[] ReadEntry(VpkEntry entry, int maxBytes)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.TotalLength > maxBytes)
        {
            throw Invalid(FilePath, $"'{entry.Path}' declara {entry.TotalLength} bytes y el máximo es {maxBytes}");
        }

        var buffer = new byte[entry.TotalLength];
        using var stream = new MemoryStream(buffer);
        CopyEntryTo(entry, stream);
        return buffer;
    }

    /// <summary>Streams the complete file data (preload + archive part) into <paramref name="destination"/>.</summary>
    /// <summary>Read buffer for file data: large sequential reads (1 MiB) instead of 64 KiB round trips on multi-GB merges.</summary>
    public const int CopyBufferSize = 1 << 20;

    public void CopyEntryTo(VpkEntry entry, Stream destination, Crc32? crc = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(destination);
        // The streams are unbuffered (bufferSize 1): CopyRange reads in large chunks itself, so a per-entry FileStream buffer
        // would only be one more large allocation per file of the package.
        if (entry.PreloadLength > 0)
        {
            using var dir = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
            CopyRange(dir, entry.PreloadOffset, entry.PreloadLength, destination, crc);
        }

        if (entry.EntryLength > 0)
        {
            var archivePath = GetArchivePath(entry.ArchiveIndex);
            using var fs = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
            var start = entry.IsInDirFile ? DataStart + entry.EntryOffset : entry.EntryOffset;
            if (start + entry.EntryLength > fs.Length)
            {
                throw Invalid(FilePath, $"datos de '{entry.Path}' fuera del archivo");
            }

            CopyRange(fs, start, entry.EntryLength, destination, crc);
        }
    }

    private static void CopyRange(FileStream source, long offset, long length, Stream destination, Crc32? crc)
    {
        source.Seek(offset, SeekOrigin.Begin);
        // Pooled: a package has tens of thousands of entries, and a fresh large array per entry would churn the heap.
        var size = (int)Math.Min(length, CopyBufferSize);
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(size);
        try
        {
            var remaining = length;
            while (remaining > 0)
            {
                var read = source.Read(buffer, 0, (int)Math.Min(size, remaining));
                if (read <= 0)
                {
                    throw new EndOfStreamException("Fin de archivo inesperado al leer un VPK.");
                }

                crc?.Append(buffer.AsSpan(0, read));
                destination.Write(buffer, 0, read);
                remaining -= read;
            }
        }
        finally
        {
            System.Buffers.ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static ModLoaderException Invalid(string path, string reason) =>
        new(ErrorCode.InvalidFormat, $"VPK inválido '{System.IO.Path.GetFileName(path)}': {reason}.");
}

using System.Buffers.Binary;
using System.Text;
using ModLoader.Vpk;

namespace ModLoader.Tests.TestSupport;

/// <summary>
/// Spec-level VPK encoder kept deliberately independent from <see cref="VpkWriter"/> so reader tests
/// do not just validate the writer against itself. Supports v1/v2, preload bytes and split archives.
/// </summary>
public sealed class RawVpkBuilder
{
    private readonly List<(string Ext, string Dir, string Name, byte[] Data, int Preload, bool Split)> _files = [];

    public RawVpkBuilder Add(string ext, string dir, string name, byte[] data, int preload = 0, bool split = false)
    {
        _files.Add((ext, dir, name, data, preload, split));
        return this;
    }

    public RawVpkBuilder AddText(string path, string text)
    {
        var dir = Path.GetDirectoryName(path)?.Replace('\\', '/');
        var ext = Path.GetExtension(path).TrimStart('.');
        Add(ext.Length == 0 ? " " : ext, string.IsNullOrEmpty(dir) ? " " : dir, Path.GetFileNameWithoutExtension(path), Encoding.UTF8.GetBytes(text));
        return this;
    }

    /// <summary>Writes &lt;dirPath&gt; (and &lt;stem&gt;_000.vpk when split entries exist). Returns the dir file path.</summary>
    public string Build(string dirPath, int version = 1, Action<byte[]>? corruptTree = null)
    {
        var tree = new MemoryStream();
        var embedded = new MemoryStream();
        var split = new MemoryStream();
        foreach (var extGroup in _files.GroupBy(f => f.Ext))
        {
            WriteZ(tree, extGroup.Key);
            foreach (var dirGroup in extGroup.GroupBy(f => f.Dir))
            {
                WriteZ(tree, dirGroup.Key);
                foreach (var f in dirGroup)
                {
                    WriteZ(tree, f.Name);
                    var rest = f.Data.AsSpan(f.Preload);
                    var target = f.Split ? split : embedded;
                    var entry = new byte[18];
                    BinaryPrimitives.WriteUInt32LittleEndian(entry, Crc32.Compute(f.Data));
                    BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), (ushort)f.Preload);
                    BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(6), f.Split ? (ushort)0 : (ushort)0x7FFF);
                    BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(8), (uint)target.Position);
                    BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(12), (uint)rest.Length);
                    BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(16), 0xFFFF);
                    tree.Write(entry);
                    tree.Write(f.Data, 0, f.Preload);
                    target.Write(rest);
                }

                tree.WriteByte(0);
            }

            tree.WriteByte(0);
        }

        tree.WriteByte(0);
        var treeBytes = tree.ToArray();
        corruptTree?.Invoke(treeBytes);

        using var outFile = File.Create(dirPath);
        var header = new byte[version == 1 ? 12 : 28];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 0x55AA1234);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), (uint)version);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), (uint)treeBytes.Length);
        if (version == 2)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(12), (uint)embedded.Length);
        }

        outFile.Write(header);
        outFile.Write(treeBytes);
        outFile.Write(embedded.ToArray());

        if (split.Length > 0)
        {
            var name = Path.GetFileNameWithoutExtension(dirPath);
            var stem = name.EndsWith("_dir", StringComparison.Ordinal) ? name[..^4] : name;
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(dirPath)!, $"{stem}_000.vpk"), split.ToArray());
        }

        return dirPath;
    }

    /// <summary>For <see cref="Build"/>'s corruptTree: makes the entry named <paramref name="name"/> (file name without extension) declare <paramref name="length"/> bytes.</summary>
    public static void DeclareLength(byte[] tree, string name, uint length)
    {
        var at = tree.AsSpan().IndexOf(Encoding.UTF8.GetBytes(name + "\0")) + name.Length + 1;
        BinaryPrimitives.WriteUInt32LittleEndian(tree.AsSpan(at + 12), length);
    }

    private static void WriteZ(Stream s, string v)
    {
        s.Write(Encoding.UTF8.GetBytes(v));
        s.WriteByte(0);
    }
}

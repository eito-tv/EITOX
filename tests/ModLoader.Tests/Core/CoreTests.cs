using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Core;

public class PathGuardTests
{
    [Theory]
    [InlineData("vpks/123.vpk", true)]
    [InlineData("icon.png", true)]
    [InlineData("../evil.dll", false)]
    [InlineData("vpks/../../evil", false)]
    [InlineData("C:/Windows/x", false)]
    [InlineData("/abs", false)]
    [InlineData("\\abs", false)]
    [InlineData("a//b", false)]
    [InlineData("", false)]
    public void IsSafeRelativeEntry(string entry, bool expected) =>
        Assert.Equal(expected, PathGuard.IsSafeRelativeEntry(entry));

    [Fact]
    public void EnsureWithin_RejectsTraversal()
    {
        using var t = new TempDir();
        var ex = Assert.Throws<ModLoaderException>(() => PathGuard.EnsureWithin(t.Path, "..\\outside.txt"));
        Assert.Equal(ErrorCode.PathOutsideRoot, ex.Code);
    }

    [Fact]
    public void EnsureWithin_RejectsSiblingWithSamePrefix()
    {
        using var t = new TempDir();
        var root = t.Combine("game");
        Assert.Throws<ModLoaderException>(() => PathGuard.EnsureWithin(root, t.Combine("game2", "x")));
    }

    [Fact]
    public void EnsureWithin_AcceptsChild()
    {
        using var t = new TempDir();
        Assert.Equal(t.Combine("a", "b.txt"), PathGuard.EnsureWithin(t.Path, "a/b.txt"));
    }

    [Theory]
    [InlineData("Mi pack: v2?", "Mi pack_ v2_")]
    [InlineData("   ", "sin_nombre")]
    [InlineData("..", "sin_nombre")]
    public void ToSafeFileName(string input, string expected) => Assert.Equal(expected, PathGuard.ToSafeFileName(input));
}

public class AtomicFileTests
{
    [Fact]
    public void WriteAllText_ReplacesContentAndLeavesNoTempFiles()
    {
        using var t = new TempDir();
        var path = t.WriteFile("f.txt", "old");
        AtomicFile.WriteAllText(path, "new");
        Assert.Equal("new", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(t.Path));
    }

    [Fact]
    public void WriteAllText_OverwritesReadOnlyFile()
    {
        using var t = new TempDir();
        var path = t.WriteFile("ro.txt", "old");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        AtomicFile.WriteAllText(path, "new");
        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public void Write_FailingWriterKeepsOriginal()
    {
        using var t = new TempDir();
        var path = t.WriteFile("f.bin", "keep");
        Assert.Throws<InvalidOperationException>(() => AtomicFile.Write(path, _ => throw new InvalidOperationException()));
        Assert.Equal("keep", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(t.Path));
    }

    [Fact]
    public void Sha256_KnownVector() =>
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", AtomicFile.Sha256("abc"u8));
}

public class OperationLogTests
{
    [Fact]
    public void Jsonl_WritesOneLinePerEntry()
    {
        using var t = new TempDir();
        var log = new JsonlOperationLog(t.Path);
        log.Info("test", "hola", new Dictionary<string, string> { ["k"] = "v" });
        log.Error("test", "fallo", new IOException("disco"));
        var lines = File.ReadAllLines(log.CurrentFile);
        Assert.Equal(2, lines.Length);
        Assert.Contains("\"Level\":\"Info\"", lines[0], StringComparison.Ordinal);
        Assert.Contains("IOException", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Composite_FansOut()
    {
        var a = new MemoryOperationLog();
        var b = new MemoryOperationLog();
        new CompositeOperationLog(a, b).Warn("op", "m");
        Assert.Single(a.Entries);
        Assert.Single(b.Entries);
    }
}

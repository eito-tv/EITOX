using ModLoader.Core;
using ModLoader.Install;

namespace ModLoader.Tests.Install;

/// <summary>P-6 y P-7 de la revisión de Juan a #49.</summary>
public class ProgressAndRecordCacheTests
{
    [Fact]
    public async Task MountReportsEveryStepInOrderBeforeItReturns()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", new string('a', 5000)));
        f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", new string('b', 5000)));
        var mods = f.Scan();
        var reports = new List<MountProgress>();

        // On a worker thread, as the interface runs it: no synchronization context there.
        await Task.Run(() => f.Engine.Mount(mods, progress: new InlineProgress<MountProgress>(reports.Add)));
        var seen = reports.ToList();

        Assert.NotEmpty(seen);
        var last = seen[^1];
        Assert.Equal(new MountProgress("verificando", last.Total, last.Total), last);
        var firstVerify = seen.FindIndex(p => p.Phase == "verificando");
        Assert.All(seen.Skip(firstVerify), p => Assert.Equal("verificando", p.Phase)); // no merge report after verifying began
        foreach (var phase in seen.GroupBy(p => p.Phase))
        {
            var done = phase.Select(p => p.Done).ToList();
            Assert.Equal(done.Order().ToList(), done); // the bar never goes back
        }
    }

    [Fact]
    public void PackageRecordIsReadAgainWhenRewrittenWithSameLengthAndWriteTime()
    {
        using var f = new EngineFixture();
        var ownership = new OwnershipRegistry(f.Paths, f.Log);
        var pak = Path.Combine(f.Game.Root, "pak.vpk");
        // One timestamp for both writes: the JSON drops trailing zeros of the fraction, so two DateTime.UtcNow can differ in length.
        var written = DateTime.UtcNow;
        ownership.SetPackage(new PackageRecord(pak, 10, written, ["a"], []));
        Assert.Equal(["a"], ownership.Package!.ModIds);

        // FAT keeps the write time in 2 s steps: a rewrite of the same length right after looks untouched by date and size.
        var file = Path.Combine(f.Paths.Config, "versus-package.json");
        var stamp = File.GetLastWriteTimeUtc(file);
        var length = new FileInfo(file).Length;
        ownership.SetPackage(new PackageRecord(pak, 10, written, ["b"], []));
        File.SetLastWriteTimeUtc(file, stamp);
        Assert.Equal(length, new FileInfo(file).Length);

        Assert.Equal(["b"], ownership.Package!.ModIds);
    }

    [Fact]
    public void LocalCopiesAreReadAgainWhenRewrittenWithSameLengthAndWriteTime()
    {
        using var f = new EngineFixture();
        var ownership = new OwnershipRegistry(f.Paths, f.Log);
        var local = Path.Combine(f.Game.AddonsDir, "l.vpk");
        var created = DateTimeOffset.Now;
        ownership.AddLocalCopy(new LocalCopyRecord("w1", "w.vpk", local, "l.vpk", "00", true, created));
        Assert.Equal("w1", Assert.Single(ownership.LocalCopies).SourceId);

        var file = Path.Combine(f.Paths.Config, "local-copies.json");
        var stamp = File.GetLastWriteTimeUtc(file);
        var length = new FileInfo(file).Length;
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"w1\"", "\"w2\"", StringComparison.Ordinal));
        File.SetLastWriteTimeUtc(file, stamp);
        Assert.Equal(length, new FileInfo(file).Length);

        Assert.Equal("w2", Assert.Single(ownership.LocalCopies).SourceId);
    }
}

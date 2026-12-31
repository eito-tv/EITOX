using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Tests.Install;

namespace ModLoader.Tests.Backup;

/// <summary>Regression tests for audit findings A1 (concurrency), A2 (pak backups) and A3 (pruning).</summary>
public class OperationLockTests
{
    [Fact]
    public void A1_ParallelOperationsNeverLoseAddonListChanges()
    {
        using var f = new EngineFixture();
        for (var i = 0; i < 4; i++)
        {
            f.AddInstalled($"m{i}.vpk", b => b.AddText($"f{i}.txt", "x"));
        }

        var mods = f.Scan();
        for (var round = 0; round < 10; round++)
        {
            f.Engine.SetEnabled(mods, false);
            Parallel.For(0, 4, i => f.Engine.SetEnabled([mods[i]], true));
            var list = AddonListFile.Load(f.Game.AddonListPath);
            Assert.All(mods, m => Assert.True(list.Get(m.AddonListKey), $"ronda {round}: {m.FileName} perdido"));
        }
    }

    [Fact]
    public void A1_SecondInstanceWaitsAndTimesOutWhileFirstHoldsTheLock()
    {
        using var f = new BackupFixture();
        var other = new TransactionJournal(f.Paths, f.Store, f.Trash, f.Log) { LockTimeout = TimeSpan.FromMilliseconds(300) };
        using (var tx = f.Journal.Begin("larga", []))
        {
            var ex = Assert.Throws<ModLoaderException>(() => other.Begin("concurrente", []));
            Assert.Equal(ErrorCode.Conflict, ex.Code);
            tx.Commit();
        }

        using var next = other.Begin("después", []);
        next.Commit();
    }

    [Fact]
    public void A1_LockIsReleasedAfterRollbackAndFailedBegin()
    {
        using var f = new BackupFixture();
        f.Journal.LockTimeout = TimeSpan.FromMilliseconds(300);
        Assert.Throws<InvalidOperationException>(() =>
        {
            using var tx = f.Journal.Begin("falla", []);
            tx.Step("x", () => throw new InvalidOperationException());
        });

        using var again = f.Journal.Begin("libre", []);
        again.Commit();
    }

    [Fact]
    public void A1_RecoveryRollbackWaitsForRunningOperation()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("a.txt", "v1");
        var crashed = f.Journal.Begin("caída", [file]);
        crashed.Step("x", () => File.WriteAllText(file, "v2"));
        crashed.SimulateCrash();

        var running = f.Journal.Begin("en curso", []);
        var recovery = new TransactionJournal(f.Paths, f.Store, f.Trash, f.Log) { LockTimeout = TimeSpan.FromMilliseconds(300) };
        Assert.Throws<ModLoaderException>(() => recovery.Rollback(crashed.Record));
        running.Commit();

        recovery.Rollback(crashed.Record);
        Assert.Equal("v1", File.ReadAllText(file));
    }
}

public class RetentionTests
{
    [Fact]
    public void A3_CommitPrunesOldBackupsAndJournalButKeepsBaselineAndPending()
    {
        using var f = new BackupFixture();
        f.Journal.RetainedHistory = 5;
        var file = f.Dir.WriteFile("game/addonlist.txt", "0");

        var pending = f.Journal.Begin("pendiente", [file]);
        pending.SimulateCrash();

        for (var i = 1; i <= 12; i++)
        {
            using var tx = f.Journal.Begin($"op {i}", [file], baseline: true);
            tx.Step("w", () => File.WriteAllText(file, i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            tx.Commit();
        }

        var sets = f.Store.List();
        Assert.Single(sets, s => s.IsBaseline);
        Assert.Contains(sets, s => s.Id == pending.Record.BackupSetId);
        Assert.True(sets.Count(s => !s.IsBaseline) <= 6, $"{sets.Count(s => !s.IsBaseline)} respaldos no base");
        Assert.True(Directory.GetFiles(f.Paths.Journal, "*.json").Length <= 6);
        Assert.Single(f.Journal.FindInterrupted());
        Assert.Contains(f.Log.Entries, e => e.Operation == "maintenance");
    }
}

public class MountStorageTests
{
    private static long DirSize(string d) =>
        Directory.Exists(d) ? Directory.GetFiles(d, "*", SearchOption.AllDirectories).Sum(p => new FileInfo(p).Length) : 0;

    [Fact]
    public void A2_RemountDoesNotCopyThePakIntoBackups()
    {
        using var f = new EngineFixture();
        var big = new byte[2 * 1024 * 1024];
        Random.Shared.NextBytes(big);
        f.AddInstalled("big.vpk", b => b.Add("bin", "data", "big", big));
        var mods = f.Scan();

        f.Engine.Mount(mods);
        var afterFirst = DirSize(f.Paths.Backups);
        f.Engine.Mount(mods);
        f.Engine.Mount(mods);
        var growth = DirSize(f.Paths.Backups) - afterFirst;

        Assert.True(growth < 64 * 1024, $"los respaldos crecieron {growth} bytes");
        Assert.True(afterFirst < big.Length / 2, $"primer montaje respaldó {afterFirst} bytes");
    }

    [Fact]
    public void A2_UnmountDeletesGeneratedPakInsteadOfFillingTheTrash()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.Engine.Mount(f.Scan());
        f.Engine.Unmount();
        Assert.Empty(Directory.EnumerateFileSystemEntries(f.Engine.MountDir)); // the mods folder stays, without EITOX's files
        Assert.Empty(f.Trash.List());
    }

    [Fact]
    public void A2_FolderWithoutMarkerIsNotOursAndIsLeftAlone()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.Engine.Mount(f.Scan());
        File.Delete(Path.Combine(f.Engine.MountDir, InstallEngine.MountMarkerName));
        // Rewritten by someone else: no longer the package ModLoader recorded, so it is not ours to delete.
        File.AppendAllText(Path.Combine(f.Engine.MountDir, InstallEngine.PakName), "x");
        f.Engine.Unmount();
        Assert.False(f.Engine.GetMountState().LinePresent);
        Assert.True(File.Exists(Path.Combine(f.Engine.MountDir, InstallEngine.PakName)));
        Assert.Empty(f.Trash.List());
    }

    [Fact]
    public void RestoreOriginalsIsItselfReversible()
    {
        using var f = new EngineFixture();
        var original = File.ReadAllText(f.Game.AddonListPath);
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.Engine.SetEnabled(f.Scan(), true);
        var changed = File.ReadAllText(f.Game.AddonListPath);

        f.Engine.RestoreOriginals(userConfirmed: true);
        Assert.Equal(original, File.ReadAllText(f.Game.AddonListPath));

        var restoreSet = f.Backups.List().First(s => s.Label == "Antes de: Volver al juego original");
        f.Backups.Restore(restoreSet);
        Assert.Equal(changed, File.ReadAllText(f.Game.AddonListPath));
    }
}

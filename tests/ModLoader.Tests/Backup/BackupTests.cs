using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Backup;

public sealed class BackupFixture : IDisposable
{
    public BackupFixture()
    {
        Paths = new AppDataPaths(Dir.Combine("appdata"));
        Trash = new TrashBin(Paths, Log);
        Store = new BackupStore(Paths, Log, Trash);
        Journal = new TransactionJournal(Paths, Store, Trash, Log);
    }

    public TempDir Dir { get; } = new();
    public MemoryOperationLog Log { get; } = new();
    public AppDataPaths Paths { get; }
    public TrashBin Trash { get; }
    public BackupStore Store { get; }
    public TransactionJournal Journal { get; }

    public void Dispose() => Dir.Dispose();
}

public class BackupStoreTests
{
    [Fact]
    public void SnapshotAndRestoreReturnsExactBytes()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/gameinfo.txt", "original");
        var set = f.Store.Snapshot("prueba", [file]);
        File.WriteAllText(file, "modificado");
        f.Store.Restore(set);
        Assert.Equal("original", File.ReadAllText(file));
    }

    [Fact]
    public void FileThatDidNotExistIsMovedToTrashOnRestore()
    {
        using var f = new BackupFixture();
        var file = f.Dir.Combine("game", "nuevo.cfg");
        var set = f.Store.Snapshot("prueba", [file]);
        f.Dir.WriteFile("game/nuevo.cfg", "creado después");
        f.Store.Restore(set);
        Assert.False(File.Exists(file));
        Assert.Single(f.Trash.List());
    }

    [Fact]
    public void DamagedBackupIsNotRestored()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/a.txt", "v1");
        var set = f.Store.Snapshot("prueba", [file]);
        var stored = Path.Combine(f.Paths.Backups, set.Id, set.Entries[0].StoredName!);
        File.WriteAllText(stored, "manipulado");
        File.WriteAllText(file, "v2");
        var ex = Assert.Throws<ModLoaderException>(() => f.Store.Restore(set));
        Assert.Equal(ErrorCode.IntegrityMismatch, ex.Code);
        Assert.Equal("v2", File.ReadAllText(file));
    }

    [Fact]
    public void BaselineIsTakenOnceAndNeverPruned()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/gameinfo.txt", "pristine");
        f.Store.EnsureBaseline([file]);
        File.WriteAllText(file, "changed");
        f.Store.EnsureBaseline([file]);
        for (var i = 0; i < 5; i++)
        {
            f.Store.Snapshot($"s{i}", [file]);
        }

        Assert.Equal(4, f.Store.Prune(keep: 1));
        var baseline = Assert.Single(f.Store.List(), s => s.IsBaseline);
        f.Store.Restore(baseline);
        Assert.Equal("pristine", File.ReadAllText(file));
    }
}

public class TrashBinTests
{
    [Fact]
    public void MoveAndRestoreFileAndDirectory()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("x/a.vpk", "data");
        var dir = f.Dir.Combine("x", "mods");
        f.Dir.WriteFile("x/mods/pak01_dir.vpk", "pak");

        var fileItem = f.Trash.Move(file, "test");
        var dirItem = f.Trash.Move(dir, "test");
        Assert.False(File.Exists(file));
        Assert.False(Directory.Exists(dir));

        f.Trash.RestoreItem(fileItem);
        f.Trash.RestoreItem(dirItem);
        Assert.Equal("data", File.ReadAllText(file));
        Assert.Equal("pak", File.ReadAllText(Path.Combine(dir, "pak01_dir.vpk")));
        Assert.Empty(f.Trash.List());
    }

    [Fact]
    public void RestoreRefusesToOverwrite()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("a.txt", "old");
        var item = f.Trash.Move(file, "t");
        f.Dir.WriteFile("a.txt", "new");
        Assert.Throws<ModLoaderException>(() => f.Trash.RestoreItem(item));
        Assert.Equal("new", File.ReadAllText(file));
    }

    // H-6: one damaged trash/*/item.json must not take down the trash list; the rest is still listed and the file stays.
    [Fact]
    public void CorruptItemIsSkippedNotFatal()
    {
        using var f = new BackupFixture();
        var good = f.Trash.Move(f.Dir.WriteFile("a.txt", "a"), "t");
        var bad = f.Trash.Move(f.Dir.WriteFile("b.txt", "b"), "t");
        var broken = Path.Combine(f.Paths.Trash, bad.Id, "item.json");
        File.WriteAllText(broken, "{ \"Id\": ");

        Assert.Equal([good.Id], f.Trash.List().Select(i => i.Id));
        Assert.True(File.Exists(broken));
        Assert.Contains(f.Log.Entries, e => e.Level == ModLoader.Logging.LogLevel.Error);
    }

    [Fact]
    public void PurgeRemovesPermanently()
    {
        using var f = new BackupFixture();
        var item = f.Trash.Move(f.Dir.WriteFile("a.txt", "x"), "t");
        f.Trash.PurgeItem(item);
        Assert.Empty(f.Trash.List());
    }
}

public class TransactionJournalTests
{
    [Fact]
    public void CommittedTransactionKeepsChanges()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/gameinfo.txt", "v1");
        using (var tx = f.Journal.Begin("editar", [file]))
        {
            tx.Step("escribir", () => File.WriteAllText(file, "v2"));
            tx.Commit();
        }

        Assert.Equal("v2", File.ReadAllText(file));
        Assert.Empty(f.Journal.FindInterrupted());
    }

    [Fact]
    public void ExceptionRollsBackFilesAndCreatedPaths()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/gameinfo.txt", "v1");
        var created = f.Dir.Combine("game", "mods");
        Assert.Throws<InvalidOperationException>(() =>
        {
            using var tx = f.Journal.Begin("fallida", [file]);
            tx.Step("editar", () => File.WriteAllText(file, "v2"));
            tx.TrackCreated(created);
            tx.Step("crear", () => Directory.CreateDirectory(created));
            tx.Step("explota", () => throw new InvalidOperationException("boom"));
        });

        Assert.Equal("v1", File.ReadAllText(file));
        Assert.False(Directory.Exists(created));
        Assert.Contains(f.Log.Entries, e => e.Operation == "tx" && e.Message.StartsWith("Revertida", StringComparison.Ordinal));
    }

    [Fact]
    public void CrashLeavesPendingRecordThatCanBeRolledBackLater()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/addonlist.txt", "antes");
        var tx = f.Journal.Begin("interrumpida", [file]);
        tx.Step("paso1", () => File.WriteAllText(file, "a medias"));
        tx.SimulateCrash();
        // Simulated crash: no Commit, no Dispose. A new journal instance (next app start) finds it.
        var journalAfterRestart = new TransactionJournal(f.Paths, f.Store, f.Trash, f.Log);
        var pending = Assert.Single(journalAfterRestart.FindInterrupted());
        Assert.Equal(["paso1"], pending.CompletedSteps);

        journalAfterRestart.Rollback(pending);

        Assert.Equal("antes", File.ReadAllText(file));
        Assert.Empty(journalAfterRestart.FindInterrupted());
    }

    [Fact]
    public void StepInProgressIsRecordedBeforeExecution()
    {
        using var f = new BackupFixture();
        var tx = f.Journal.Begin("x", []);
        string? seen = null;
        tx.Step("medio", () => seen = new TransactionJournal(f.Paths, f.Store, f.Trash, f.Log).FindInterrupted()[0].CurrentStep);
        Assert.Equal("medio", seen);
        tx.Commit();
    }

    [Fact]
    public void PreExistingPathsAreNeverTrackedAsCreated()
    {
        using var f = new BackupFixture();
        var existing = f.Dir.WriteFile("keep.txt", "mine");
        var tx = f.Journal.Begin("x", []);
        tx.TrackCreated(existing);
        tx.Dispose();
        Assert.True(File.Exists(existing));
    }
}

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

    [Theory]
    [InlineData("Antes de: Poner mods en el juego", "Poner mods en el juego")]
    [InlineData("Estado original", "Estado original")]
    public void ACopyKnowsTheChangeItWasMadeBefore(string label, string change) =>
        Assert.Equal(change, new BackupSet("1", label, DateTimeOffset.Now, false, []).Change);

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
    public void ReportsItsSizeAndEmptiesOnlyWithConfirmation()
    {
        using var t = new TempDir();
        var trash = new TrashBin(new AppDataPaths(t.Combine("app")), new MemoryOperationLog());
        Assert.Equal(0, trash.TotalBytes());
        trash.Move(t.WriteFile("juego/a.vpk", new byte[1000]), "prueba");
        trash.Move(t.WriteFile("juego/b.vpk", new byte[500]), "prueba");
        Assert.True(trash.TotalBytes() >= 1500);
        Assert.Equal(2, trash.List().Count);

        Assert.Throws<ModLoaderException>(() => trash.PurgeAll(userConfirmed: false));
        Assert.Equal(2, trash.List().Count);
        Assert.Equal(2, trash.PurgeAll(userConfirmed: true));
        Assert.Empty(trash.List());
        Assert.True(trash.TotalBytes() < 1500);
    }

    [Theory]
    [InlineData(@"C:\Juegos\left4dead2\addons\mi mod.vpk", "mi mod.vpk")]
    [InlineData(@"C:\Juegos\left4dead2\mods\", "mods")]
    public void AnItemIsCalledLikeItsFileNotItsPath(string path, string name) =>
        Assert.Equal(name, new TrashItem("1", path, "prueba", DateTimeOffset.Now, false).Name);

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

    // H-2: a rollback that fails inside Dispose must not replace the error that caused it.
    [Fact]
    public void FailedRollbackDoesNotHideTheOriginalError()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/gameinfo.txt", "v1");
        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            using var tx = f.Journal.Begin("fallida", [file]);
            Directory.Delete(Path.Combine(f.Paths.Backups, tx.Record.BackupSetId), recursive: true);
            tx.Step("explota", () => throw new InvalidOperationException("error original"));
        });

        Assert.Equal("error original", ex.Message);
        Assert.IsType<ModLoaderException>(ex.Data["rollback"]);
        Assert.Contains(f.Log.Entries, e => e.Level == LogLevel.Error && e.Operation == "tx" && e.Message.Contains("explota", StringComparison.Ordinal));
    }

    // H-2: with its backup gone the record is abandoned (kept for Diagnostics), never Pending forever.
    [Fact]
    public void MissingBackupLeavesNoEternalPendingRecord()
    {
        using var f = new BackupFixture();
        var file = f.Dir.WriteFile("game/addonlist.txt", "antes");
        var tx = f.Journal.Begin("interrumpida", [file]);
        tx.SimulateCrash();
        Directory.Delete(Path.Combine(f.Paths.Backups, tx.Record.BackupSetId), recursive: true);
        var record = Assert.Single(f.Journal.FindInterrupted());

        Assert.Equal(ErrorCode.NotFound, Assert.Throws<ModLoaderException>(() => f.Journal.Rollback(record)).Code);

        Assert.Empty(f.Journal.FindInterrupted());
        var abandoned = Assert.Single(f.Journal.FindRecentlyAbandoned());
        Assert.Equal(TransactionState.Abandoned, abandoned.State);
        Assert.Equal([Path.GetFullPath(file)], abandoned.Files);
        Assert.Contains(f.Log.Entries, e => e.Level == LogLevel.Warning && e.Operation == "tx");
    }

    // H-2: a restore that stops halfway on a damaged copy is abandoned with the path that failed.
    [Fact]
    public void HalfRestoreOnIntegrityMismatchIsAbandonedWithThePath()
    {
        using var f = new BackupFixture();
        var a = f.Dir.WriteFile("game/a.txt", "a1");
        var b = f.Dir.WriteFile("game/b.txt", "b1");
        var tx = f.Journal.Begin("dos archivos", [a, b]);
        tx.Step("editar", () => { File.WriteAllText(a, "a2"); File.WriteAllText(b, "b2"); });
        tx.SimulateCrash();
        var set = f.Store.Find(tx.Record.BackupSetId)!;
        var stored = set.Entries.Single(e => e.OriginalPath == Path.GetFullPath(b)).StoredName!;
        File.WriteAllText(Path.Combine(f.Paths.Backups, set.Id, stored), "copia dañada");

        Assert.Equal(ErrorCode.IntegrityMismatch, Assert.Throws<ModLoaderException>(() => f.Journal.Rollback(Assert.Single(f.Journal.FindInterrupted()))).Code);

        Assert.Empty(f.Journal.FindInterrupted());
        Assert.Contains(Path.GetFullPath(b), Assert.Single(f.Journal.FindRecentlyAbandoned()).AbandonReason, StringComparison.OrdinalIgnoreCase);
    }

    // H-2: at startup one failed rollback neither stops the others nor reaches the caller.
    [Fact]
    public void StartupRecoveryKeepsGoingAfterAFailedRollback()
    {
        using var f = new BackupFixture();
        var broken = f.Dir.WriteFile("game/a.txt", "a1");
        var good = f.Dir.WriteFile("game/b.txt", "b1");
        var first = f.Journal.Begin("sin respaldo", [broken]);
        first.SimulateCrash();
        Directory.Delete(Path.Combine(f.Paths.Backups, first.Record.BackupSetId), recursive: true);
        var second = f.Journal.Begin("buena", [good]);
        second.Step("editar", () => File.WriteAllText(good, "b2"));
        second.SimulateCrash();

        var results = new InterruptedRecoveryService(f.Journal, f.Log).Run(_ => true);

        Assert.Equal([RecoveryOutcome.Failed, RecoveryOutcome.RolledBack], results.Select(r => r.Outcome));
        Assert.NotNull(results[0].Error);
        Assert.Equal("b1", File.ReadAllText(good));
    }

    // H-2: abandoned records stay 14 days for Diagnostics, then go.
    [Fact]
    public void MaintainKeepsRecentAbandonedAndDropsOldOnes()
    {
        using var f = new BackupFixture();
        TransactionRecord Abandoned(string id, int daysAgo) => new()
        {
            Id = id, Name = id, BackupSetId = id, State = TransactionState.Abandoned,
            StartedAt = DateTimeOffset.Now.AddDays(-daysAgo), AbandonedAt = DateTimeOffset.Now.AddDays(-daysAgo),
        };
        f.Journal.Save(Abandoned("ayer", 1));
        f.Journal.Save(Abandoned("viejo", 15));

        using (var tx = f.Journal.Begin("cualquiera", []))
        {
            tx.Commit(); // Maintain runs after every commit
        }

        Assert.True(File.Exists(Path.Combine(f.Paths.Journal, "ayer.json")));
        Assert.False(File.Exists(Path.Combine(f.Paths.Journal, "viejo.json")));
    }

    // A record written by a future version with a state this one does not know is skipped, never deleted or rolled back.
    [Fact]
    public void UnknownStateDoesNotBreakTheJournal()
    {
        using var f = new BackupFixture();
        var future = Path.Combine(f.Paths.Journal, "futuro.json");
        File.WriteAllText(future, "{ \"Id\": \"futuro\", \"Name\": \"x\", \"StartedAt\": \"2020-01-01T00:00:00+00:00\", \"BackupSetId\": \"futuro\", \"State\": \"Pausada\" }");

        Assert.Empty(f.Journal.FindInterrupted());
        Assert.Empty(f.Journal.FindRecentlyAbandoned());
        using (var tx = f.Journal.Begin("cualquiera", []))
        {
            tx.Commit();
        }

        Assert.True(File.Exists(future));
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

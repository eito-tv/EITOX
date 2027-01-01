using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backup;

public enum TransactionState
{
    Pending,
    Committed,
    RolledBack,

    /// <summary>Could not be rolled back (backup missing or damaged, or a restore stopped halfway); kept for Diagnostics (H-2).</summary>
    Abandoned,
}

public sealed class TransactionRecord
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required DateTimeOffset StartedAt { get; init; }
    public required string BackupSetId { get; init; }
    public TransactionState State { get; set; }
    public List<string> CompletedSteps { get; init; } = [];
    public string? CurrentStep { get; set; }

    /// <summary>Files or directories this transaction created and that a rollback must remove (to the trash).</summary>
    public List<string> Created { get; init; } = [];

    /// <summary>Game files the transaction was started for (what Diagnostics can restore from a baseline if it is abandoned).</summary>
    public List<string> Files { get; init; } = [];

    /// <summary>Why it was <see cref="TransactionState.Abandoned"/>, with the path that failed when there is one.</summary>
    public string? AbandonReason { get; set; }

    public DateTimeOffset? AbandonedAt { get; set; }
}

/// <summary>
/// Write-ahead journal: the record is persisted before each step, so a crash at any point leaves a
/// Pending record that can be rolled back on the next start. Disposing without Commit rolls back.
/// Only one transaction runs at a time per data folder (see <see cref="OperationLock"/>), and closed
/// transactions are pruned automatically together with their old backups.
/// </summary>
public sealed class TransactionJournal(AppDataPaths paths, BackupStore backups, TrashBin trash, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>How long a new operation waits for a running one before giving up.</summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Non-baseline backup sets and closed journal records kept after each commit.</summary>
    public int RetainedHistory { get; set; } = 50;

    private string LockFile => Path.Combine(paths.Journal, ".operation.lock");

    /// <param name="baseline">Also keep a pristine first-ever copy of these files (taken under the same lock).</param>
    public Transaction Begin(string name, IEnumerable<string> filesToModify, bool baseline = false, PackageNote? package = null)
    {
        var files = filesToModify.ToList();
        var opLock = OperationLock.Acquire(LockFile, LockTimeout);
        try
        {
            EnsureWritable(files);
            if (baseline)
            {
                backups.EnsureBaseline(files);
            }

            var set = backups.Snapshot(BackupSet.Before + name, files, package: package);
            var record = new TransactionRecord
            {
                Id = set.Id,
                Name = name,
                StartedAt = DateTimeOffset.Now,
                BackupSetId = set.Id,
                State = TransactionState.Pending,
                Files = [.. files.Select(Path.GetFullPath)],
            };
            Save(record);
            log.Info("tx", $"Inicio: {name}", new Dictionary<string, string> { ["id"] = record.Id });
            return new Transaction(this, record, opLock);
        }
        catch
        {
            opLock.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Windows may forbid writing where the files are (an antivirus, a game of another user of the PC). Said before starting:
    /// halfway, undoing the change would be forbidden too. Every change goes through a temporary file next to the real one, as here.
    /// </summary>
    private static void EnsureWritable(IEnumerable<string> files)
    {
        foreach (var folder in files.Select(f => Path.GetDirectoryName(Path.GetFullPath(f))).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            try
            {
                using var probe = new FileStream(Path.Combine(folder, $".eitox.{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or FileNotFoundException)
            {
                throw new ModLoaderException(ErrorCode.AccessDenied,
                    $"Windows no deja que EITOX escriba en la carpeta «{Path.GetFileName(folder)}». Puede ser el antivirus: permite EITOX ahí y prueba otra vez. No se cambió nada.", ex);
            }
        }
    }

    /// <summary>How long abandoned records stay, so Diagnostics can show them.</summary>
    public TimeSpan AbandonedRetention { get; set; } = TimeSpan.FromDays(14);

    /// <summary>Abandoned within <see cref="AbandonedRetention"/>, newest first.</summary>
    public IReadOnlyList<TransactionRecord> FindRecentlyAbandoned() =>
        [.. LoadRecords().Where(r => r.State == TransactionState.Abandoned && (r.AbandonedAt ?? r.StartedAt) > DateTimeOffset.Now - AbandonedRetention)
            .OrderByDescending(r => r.AbandonedAt ?? r.StartedAt)];

    /// <summary>Transactions left Pending by a crash or power loss.</summary>
    public IReadOnlyList<TransactionRecord> FindInterrupted() =>
        [.. LoadRecords().Where(r => r.State == TransactionState.Pending).OrderBy(r => r.StartedAt)];

    /// <summary>Recovers an interrupted transaction (startup prompt or diagnostics). Waits for any running operation.</summary>
    public void Rollback(TransactionRecord record)
    {
        using var opLock = OperationLock.Acquire(LockFile, LockTimeout);
        RollbackCore(record);
    }

    internal void RollbackCore(TransactionRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        foreach (var created in Enumerable.Reverse(record.Created))
        {
            if (File.Exists(created) || Directory.Exists(created))
            {
                trash.Move(created, $"reversión de '{record.Name}'");
            }
        }

        if (backups.Find(record.BackupSetId) is not { } set)
        {
            Abandon(record, $"Falta su respaldo ({record.BackupSetId}) o está dañado.");
            throw new ModLoaderException(ErrorCode.NotFound, $"No se pudo volver atrás en «{record.Name}»: falta su copia o está dañada. Entra en «Reparar».");
        }

        try
        {
            backups.Restore(set);
        }
        catch (ModLoaderException ex) when (ex.Code == ErrorCode.IntegrityMismatch)
        {
            // Restore stops at the first damaged copy: earlier files are already back, so retrying cannot finish it either.
            Abandon(record, ex.Message);
            throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"No se pudo volver atrás del todo en «{record.Name}»: {ex.Message} Entra en «Reparar».", ex);
        }

        record.State = TransactionState.RolledBack;
        Save(record);
        log.Warn("tx", $"Revertida: {record.Name}", new Dictionary<string, string> { ["id"] = record.Id, ["paso"] = record.CurrentStep ?? "-" });
    }

    private void Abandon(TransactionRecord record, string reason)
    {
        record.State = TransactionState.Abandoned;
        record.AbandonReason = reason;
        record.AbandonedAt = DateTimeOffset.Now;
        Save(record);
        log.Warn("tx", $"Abandonada: {record.Name}. {reason}", new Dictionary<string, string> { ["id"] = record.Id, ["paso"] = record.CurrentStep ?? "-" });
    }

    internal void Save(TransactionRecord record) =>
        AtomicFile.WriteAllText(Path.Combine(paths.Journal, $"{record.Id}.json"), JsonSerializer.Serialize(record, Json));

    internal void RollbackFailed(TransactionRecord record, Exception ex) =>
        log.Error("tx", $"No se pudo revertir «{record.Name}» (paso: {record.CurrentStep ?? "-"}).", ex);

    internal void Committed(TransactionRecord record)
    {
        log.Info("tx", $"Confirmada: {record.Name}", new Dictionary<string, string> { ["id"] = record.Id });
        Maintain();
    }

    /// <summary>
    /// Keeps the newest <see cref="RetainedHistory"/> closed records and backup sets. Baselines and the
    /// backups of still-pending transactions are never removed. Runs under the operation lock.
    /// </summary>
    private void Maintain()
    {
        try
        {
            var records = LoadRecords();
            // Only finished records count towards the history; abandoned ones go by age, and a state this version does not know is never touched.
            var finished = records.Where(r => r.State is TransactionState.Committed or TransactionState.RolledBack).ToList();
            var protectedSets = records.Except(finished).Select(r => r.BackupSetId).ToHashSet(StringComparer.Ordinal);
            var removedSets = backups.Prune(RetainedHistory, protectedSets);
            var stale = finished.OrderByDescending(r => r.StartedAt).Skip(RetainedHistory)
                .Concat(records.Where(r => r.State == TransactionState.Abandoned && (r.AbandonedAt ?? r.StartedAt) <= DateTimeOffset.Now - AbandonedRetention))
                .ToList();
            foreach (var r in stale)
            {
                File.Delete(Path.Combine(paths.Journal, $"{r.Id}.json"));
            }

            if (removedSets > 0 || stale.Count > 0)
            {
                log.Info("maintenance", $"Limpieza automática: {removedSets} respaldo(s) y {stale.Count} registro(s) antiguos eliminados.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Housekeeping must never turn a successful operation into a failure.
            log.Warn("maintenance", $"No se pudo completar la limpieza automática: {ex.Message}");
        }
    }

    private List<TransactionRecord> LoadRecords()
    {
        var result = new List<TransactionRecord>();
        foreach (var f in Directory.EnumerateFiles(paths.Journal, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<TransactionRecord>(File.ReadAllText(f), Json) is { } r)
                {
                    result.Add(r);
                }
            }
            catch (JsonException ex)
            {
                log.Warn("tx", $"Registro de diario ilegible: {Path.GetFileName(f)} ({ex.Message})");
            }
        }

        return result;
    }
}

public sealed class Transaction : IDisposable
{
    private readonly TransactionJournal _journal;
    private OperationLock? _lock;
    private Exception? _failure;

    internal Transaction(TransactionJournal journal, TransactionRecord record, OperationLock opLock)
    {
        _journal = journal;
        Record = record;
        _lock = opLock;
    }

    public TransactionRecord Record { get; }

    public void Step(string name, Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        EnsurePending();
        Record.CurrentStep = name;
        _journal.Save(Record);
        try
        {
            action();
        }
        catch (Exception ex)
        {
            _failure = ex;
            throw;
        }

        Record.CompletedSteps.Add(name);
        Record.CurrentStep = null;
        _journal.Save(Record);
    }

    /// <summary>Registers a path before it is created, so a crash mid-creation is still cleaned up.</summary>
    public void TrackCreated(string path)
    {
        EnsurePending();
        var full = Path.GetFullPath(path);
        if (!File.Exists(full) && !Directory.Exists(full) && !Record.Created.Contains(full, StringComparer.OrdinalIgnoreCase))
        {
            Record.Created.Add(full);
            _journal.Save(Record);
        }
    }

    public void Commit()
    {
        EnsurePending();
        Record.State = TransactionState.Committed;
        _journal.Save(Record);
        try
        {
            _journal.Committed(Record);
        }
        finally
        {
            ReleaseLock();
        }
    }

    public void Dispose()
    {
        try
        {
            if (Record.State == TransactionState.Pending)
            {
                try
                {
                    _journal.RollbackCore(Record);
                }
                catch (Exception ex)
                {
                    // Never replaces the error that made the operation fail (H-2): logged, attached to it, and the record says what happened.
                    _journal.RollbackFailed(Record, ex);
                    _failure?.Data["rollback"] = ex;
                }
            }
        }
        finally
        {
            ReleaseLock();
        }
    }

    /// <summary>Test hook: behaves like a process crash (lock released, record left Pending, nothing rolled back).</summary>
    internal void SimulateCrash() => ReleaseLock();

    private void ReleaseLock()
    {
        _lock?.Dispose();
        _lock = null;
    }

    private void EnsurePending()
    {
        if (Record.State != TransactionState.Pending)
        {
            throw new InvalidOperationException("La transacción ya está cerrada.");
        }
    }
}

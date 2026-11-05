using ModLoader.Logging;

namespace ModLoader.Backup;

public enum RecoveryOutcome
{
    RolledBack,
    Declined,
    Failed,
}

public sealed record RecoveryResult(TransactionRecord Record, RecoveryOutcome Outcome, string? Error = null);

/// <summary>Startup recovery of interrupted operations, without UI: the app only asks and shows the results.</summary>
public sealed class InterruptedRecoveryService(TransactionJournal journal, IOperationLog log)
{
    public IReadOnlyList<RecoveryResult> Run(Func<TransactionRecord, bool> confirm)
    {
        ArgumentNullException.ThrowIfNull(confirm);
        var results = new List<RecoveryResult>();
        foreach (var tx in journal.FindInterrupted())
        {
            if (!confirm(tx))
            {
                results.Add(new(tx, RecoveryOutcome.Declined));
                continue;
            }

            try
            {
                journal.Rollback(tx);
                results.Add(new(tx, RecoveryOutcome.RolledBack));
            }
            catch (Exception ex)
            {
                // Startup must go on whatever a rollback throws; the rest are still offered and the app still loads.
                log.Error("recovery", $"No se pudo revertir «{tx.Name}» al arrancar.", ex);
                results.Add(new(tx, RecoveryOutcome.Failed, ex.Message));
            }
        }

        return results;
    }
}

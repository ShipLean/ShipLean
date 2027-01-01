using ShipLean.Backups;

namespace ShipLean.TestSupport.Backups;

// IBackupTrigger with no config and no job: it takes the lock, records the run as succeeded at once, and releases the
// lock, so a test that runs a backup over HTTP sees it finished when the 202 comes back. Busy is a refusal, as with the
// real trigger; it never refuses as NotConfigured.
public sealed class FakeBackupTrigger(IBackupLock backupLock, IBackupRunStore runs, TimeProvider clock) : IBackupTrigger
{
    public const string DestinationId = "fake";

    public async Task<BackupTriggerResult> RequestAsync(BackupTriggerKind kind, string? requestedBy, DateTimeOffset? scheduledFor, CancellationToken cancellationToken)
    {
        await using var lease = await backupLock.TryTakeAsync(cancellationToken);
        if (lease is null)
        {
            return new BackupTriggerResult(null, BackupRefusal.Busy);
        }
        var run = new BackupRun(
            Guid.NewGuid(), kind, BackupRunState.Running, scheduledFor, clock.GetUtcNow(), null, requestedBy, 0, null, null,
            null, null, null, null, null, "fake", DestinationId);
        if (await runs.TryAddRunningAsync(run, cancellationToken) is { } refusal)
        {
            return new BackupTriggerResult(null, refusal);
        }
        await runs.RecordDatabaseAsync(run.Id, $"database/fake-{run.Id:N}.dump.slbk", 0, cancellationToken);
        await runs.SucceedAsync(run.Id, new BackupOutcome(0, 0, 0), clock.GetUtcNow(), cancellationToken);
        return new BackupTriggerResult(run, null);
    }
}

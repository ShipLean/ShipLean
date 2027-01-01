using ShipLean.Backups;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Backups.Package;

// The usage event of a run that ended.
public sealed class ShipLeanBackupObserver(IUsageEvents usage) : IBackupObserver
{
    // The name the event has always had.
    private const string Source = "system:BackupJob";

    public void RunFinished(BackupRunFinished finished)
    {
        var trigger = finished.Trigger switch
        {
            BackupTriggerKind.Scheduled => "scheduled",
            BackupTriggerKind.Manual => "manual",
            _ => throw new ArgumentOutOfRangeException(nameof(finished), finished.Trigger, null),
        };
        usage.Track(new UsageEvent(
            UsageEventNames.BackupRunFinished, UsageSurface.System, UsageActor.System, null, 0,
            finished.Succeeded ? UsageOutcome.Ok : UsageOutcome.Error, null,
            (long)(finished.FinishedAt - finished.StartedAt).TotalMilliseconds, Source, finished.FinishedAt,
            new Dictionary<string, object> { [UsageProps.Provider] = finished.Provider, [UsageProps.Trigger] = trigger }));
    }
}

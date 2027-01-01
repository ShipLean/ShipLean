using ShipLean.Application.Features.Backups.Package;
using ShipLean.Backups;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.Backups.Package;

[TestFixture]
public class ShipLeanBackupObserverTests
{
    private static readonly DateTimeOffset Started = new(2026, 10, 24, 14, 0, 0, TimeSpan.Zero);

    [TestCase(BackupTriggerKind.Manual, "manual", true, UsageOutcome.Ok)]
    [TestCase(BackupTriggerKind.Scheduled, "scheduled", false, UsageOutcome.Error)]
    public void Observer_WhenRunFinishes_ShouldTrackTodaysEvent(BackupTriggerKind kind, string trigger, bool succeeded, UsageOutcome outcome)
    {
        var usage = new RecordingUsageEvents();
        var finishedAt = Started.AddSeconds(42);

        new ShipLeanBackupObserver(usage).RunFinished(new BackupRunFinished(Guid.NewGuid(), kind, "s3", succeeded, Started, finishedAt));

        usage.Events.ShouldHaveSingleItem().ShouldBeEquivalentTo(new UsageEvent(
            UsageEventNames.BackupRunFinished, UsageSurface.System, UsageActor.System, null, 0, outcome, null,
            42_000, "system:BackupJob", finishedAt,
            new Dictionary<string, object> { [UsageProps.Provider] = "s3", [UsageProps.Trigger] = trigger }));
    }
}

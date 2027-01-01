using ShipLean.Application.Features.Backups.Admin;
using ShipLean.Backups;
using ShipLean.Backups.Runs;
using ShipLean.Contracts.Backups.Dtos;
using ShipLean.TestSupport.Backups;
using BackupRunState = ShipLean.Backups.BackupRunState;

namespace ShipLean.WebApi.Tests.Backups.Admin;

[TestFixture]
public class BackupRunLabelsTests
{
    // Rows that older versions marked abandoned hold this text, so the package's must stay the same as the pinned one.
    [Test]
    public void Duration_WhenPackageMarkedRunAbandoned_ShouldBeThePinnedLabel()
    {
        var pinned = FakeBackupAdmin.Pinned<BackupRunDto>("backup-run.json", "abandoned");
        var run = new BackupRun(
            pinned.Id, BackupTriggerKind.Scheduled, BackupRunState.Failed, null, pinned.StartedAt, pinned.FinishedAt, null, 2, null, null,
            null, null, null, AbandonedRuns.Error, null, "host", "destination");

        var label = BackupRunLabels.Duration(run);

        AbandonedRuns.Error.ShouldBe(pinned.Error);
        label.ShouldBe(pinned.DurationLabel);
    }
}

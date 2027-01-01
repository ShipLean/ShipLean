using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Application.Features.Demos.Videos;
using ShipLean.Application.Features.Demos.YouTube;
using ShipLean.Application.Features.Design;
using ShipLean.Application.Features.Findings.Retention;
using ShipLean.Application.Features.Holidays;
using ShipLean.Application.Features.IssueIntake.Acceptance;
using ShipLean.Application.Features.IssueIntake.Inbox;
using ShipLean.Application.Features.IssueIntake.Outbox;
using ShipLean.Application.Features.IssueIntake.Progress;
using ShipLean.Application.Features.IssueIntake.Rounds;
using ShipLean.Application.Features.Rituals.Scheduling;
using ShipLean.Application.Features.Search.Index;
using ShipLean.Application.Features.TaskChanges.Migration;
using ShipLean.Application.Features.TaskChanges.Queue;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Backups.Schedule;

namespace ShipLean.LocalEnvironment.Hosting;

public static class HostProfiles
{
    // The hosted-service implementation types a profile removes from the app. Neither profile sends anything off the
    // machine; a Local copy does read the design system of SHIP's public repository from GitHub. Removed: no holiday feed
    // (it would call the internet) and no webhook sending (a session's outbox stays queued), no GitHub issue writes
    // (github_outbox stays queued), no issue rounds or proposals (issue_job stays queued; tests drive RoundJobWorker and
    // ProposalJobWorker), no commit queue loop in tests (they drive CommitQueueWorker), and no scheduled backups (Back up
    // now still runs: the backup worker stays). Tests drive ArchivedVideoSweeper themselves, and AutomationSweeper, so no
    // background pass ends a run a test arranged. FindingsRetentionTests starts the findings' daily pass itself, so that no
    // pass waits for a lock another test holds. Tests drive CommitCardMigration too: at startup it holds one connection while it
    // waits for a second, which starves the rest of the startup in a test host whose pool has one.
    public static IReadOnlyList<Type> RemovedHostedServices(HostProfile profile) => profile switch
    {
        HostProfile.Test => [typeof(SearchIndexHostedService), typeof(HolidayRefreshService), typeof(AgentDeliveryService), typeof(AgentStaleService), typeof(DemoYouTubePublisher), typeof(ItemVideoYouTubePublisher), typeof(GitHubOutboxDeliveryService), typeof(CommitQueueService), typeof(CommitCardMigration), typeof(DesignReadService), typeof(RoundJobService), typeof(ProposalJobService), typeof(AcceptJobService), typeof(ProgressService), typeof(BackupScheduleService), typeof(RitualSchedulerService), typeof(ArchivedVideoService), typeof(AutomationSweepService), typeof(FindingsRetentionService)],
        HostProfile.Local => [typeof(HolidayRefreshService), typeof(AgentDeliveryService), typeof(AgentStaleService), typeof(DemoYouTubePublisher), typeof(ItemVideoYouTubePublisher), typeof(GitHubOutboxDeliveryService), typeof(RoundJobService), typeof(ProposalJobService), typeof(AcceptJobService), typeof(ProgressService), typeof(BackupScheduleService), typeof(RitualSchedulerService)],
        _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "Unknown host profile."),
    };
}

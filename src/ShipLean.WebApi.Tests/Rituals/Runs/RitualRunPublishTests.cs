using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Events;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Rituals;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Demos;

namespace ShipLean.WebApi.Tests.Rituals.Runs;

// IRitualRunStarter.PublishAsync (C4's usage table): one ritual.run_started for every run, with its outcome, trigger, surface, actor and reason, and
// one RitualChanged for the project and ritual. Over HTTP, Run now is counted once (the map marks it self-emitted) and a press that is a conflict counts nothing.
[TestFixture]
public class RitualRunPublishTests : ApiFixture
{
    private static readonly DateTimeOffset Due = new(2030, 3, 4, 19, 0, 0, TimeSpan.Zero);

    private TeeProjectEvents _events = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IProjectEvents>();
        services.AddSingleton<IProjectEvents>(provider => _events = new TeeProjectEvents(ActivatorUtilities.CreateInstance<InMemoryProjectEvents>(provider)));
    };

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private IReadOnlyList<UsageEvent> RunStartedOf(Guid projectId)
        => [.. Recorder.Events.Where(e => e.Name == UsageEventNames.RitualRunStarted && e.ProjectId == projectId)];

    private IReadOnlyList<RitualChanged> ChangesOf(Guid ritualId) => [.. _events.Published.OfType<RitualChanged>().Where(e => e.RitualId == ritualId)];

    private async Task<RitualRunStarted> WriteAndPublishAsync(Func<IRitualRunStarter, NpgsqlTransaction, Task<RitualRunStarted>> write)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var starter = scope.ServiceProvider.GetRequiredService<IRitualRunStarter>();
        await using var connection = await scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var started = await write(starter, transaction);
        await transaction.CommitAsync();
        await starter.PublishAsync(started, CancellationToken.None);
        return started;
    }

    private Task<RitualRunStarted> ScheduledAsync(Guid ritual, int hoursLater = 0)
        => WriteAndPublishAsync((starter, transaction) => starter.StartAsync(transaction, new RitualRunRequest(ritual, RitualRunTrigger.Schedule, Due.AddHours(hoursLater), null), CancellationToken.None));

    private Task<RitualRunStarted> ManualAsync(Guid ritual, Guid by)
        => WriteAndPublishAsync((starter, transaction) => starter.StartAsync(transaction, new RitualRunRequest(ritual, RitualRunTrigger.Manual, null, by), CancellationToken.None));

    private Task<RitualRunStarted> MissedAsync(Guid ritual)
        => WriteAndPublishAsync((starter, transaction) => starter.RecordMissedAsync(transaction, new RitualMissedRuns(ritual, Due.AddHours(2), 3, TimeSpan.FromHours(6)), CancellationToken.None));

    private async Task<(Guid Project, Guid Ritual, Guid Connection)> ArrangeAsync(bool ritualsOn = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api, ritualsOn);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);
        return (project.ProjectId, ritual, project.ConnectionId);
    }

    [Test]
    public async Task Publish_ForAStartedScheduledRun_ShouldTrackOkWithTheScheduleTriggerTheSystemSurfaceAndActorAndNoReason()
    {
        var (project, ritual, _) = await ArrangeAsync();

        var started = await ScheduledAsync(ritual);

        started.Outcome.ShouldBe(RitualRunOutcome.Started);
        var tracked = RunStartedOf(project).ShouldHaveSingleItem();
        (tracked.Outcome, tracked.Surface, tracked.Actor, tracked.Properties.ContainsKey(UsageProps.Reason), tracked.Properties[UsageProps.Trigger])
            .ShouldBe((UsageOutcome.Ok, UsageSurface.System, UsageActor.System, false, "schedule"));
    }

    [Test]
    public async Task Publish_ForAStartedRunNow_ShouldTrackOkWithTheManualTriggerTheWebSurfaceAndTheAdminWhoPressedAsActor()
    {
        var (project, ritual, _) = await ArrangeAsync();

        var started = await ManualAsync(ritual, SeedIds.Users.Priya);

        started.Outcome.ShouldBe(RitualRunOutcome.Started);
        var tracked = RunStartedOf(project).ShouldHaveSingleItem();
        (tracked.Outcome, tracked.Surface, tracked.Actor, tracked.Properties.ContainsKey(UsageProps.Reason), tracked.Properties[UsageProps.Trigger])
            .ShouldBe((UsageOutcome.Ok, UsageSurface.Web, UsageActor.ForUser(SeedIds.Users.Priya), false, "manual"));
    }

    [Test]
    public async Task Publish_ForASkippedRun_ShouldTrackCancelledWithItsReason()
    {
        var (project, ritual, connection) = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await RitualSeeds.InsertStartedRunAsync(database, ritual, connection, "working");

        var started = await ScheduledAsync(ritual);

        started.Reason.ShouldBe(RitualRunReason.StillRunning);
        var tracked = RunStartedOf(project).ShouldHaveSingleItem();
        (tracked.Outcome, tracked.Properties[UsageProps.Reason], tracked.Properties[UsageProps.Trigger]).ShouldBe((UsageOutcome.Cancelled, "stillRunning", "schedule"));
    }

    [Test]
    public async Task Publish_ForABlockedRun_ShouldTrackErrorWithItsReason()
    {
        var (project, ritual, _) = await ArrangeAsync(ritualsOn: false);

        var started = await ScheduledAsync(ritual);

        started.Outcome.ShouldBe(RitualRunOutcome.Blocked);
        var tracked = RunStartedOf(project).ShouldHaveSingleItem();
        (tracked.Outcome, tracked.Properties[UsageProps.Reason]).ShouldBe((UsageOutcome.Error, "ritualsOff"));
    }

    [Test]
    public async Task Publish_ForAMissedRun_ShouldTrackCancelledWithTheReasonMissed()
    {
        var (project, ritual, _) = await ArrangeAsync();

        await MissedAsync(ritual);

        var tracked = RunStartedOf(project).ShouldHaveSingleItem();
        (tracked.Outcome, tracked.Surface, tracked.Properties[UsageProps.Reason], tracked.Properties[UsageProps.Trigger]).ShouldBe((UsageOutcome.Cancelled, UsageSurface.System, "missed", "schedule"));
    }

    [Test]
    public async Task Publish_ForAScheduledRunStartedOrSkippedOrBlockedOrMissed_ShouldAnnounceOneRitualChangedEach()
    {
        var (project, ritual, _) = await ArrangeAsync();
        var (blockedProject, blockedRitual, _) = await ArrangeAsync(ritualsOn: false);

        await ScheduledAsync(ritual);
        var afterStarted = ChangesOf(ritual).Count;
        await ScheduledAsync(ritual, 1);
        var afterSkipped = ChangesOf(ritual).Count;
        await ScheduledAsync(blockedRitual);
        await MissedAsync(ritual);

        (afterStarted, afterSkipped, ChangesOf(ritual).Count, ChangesOf(blockedRitual).Count).ShouldBe((1, 2, 3, 1));
        (ChangesOf(ritual).All(e => e.ProjectId == project), ChangesOf(blockedRitual).All(e => e.ProjectId == blockedProject)).ShouldBe((true, true));
    }

    [Test]
    public async Task RunNow_OverHttp_ShouldTrackRunStartedOnceAsTheAdminOnTheWeb()
    {
        var (project, ritual, _) = await ArrangeAsync();

        using var response = await Api.PostJsonAsync($"api/projects/{project}/rituals/{ritual}/run-now");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tracked = RunStartedOf(project).ShouldHaveSingleItem();
        (tracked.Outcome, tracked.Surface, tracked.Actor, tracked.Properties[UsageProps.Trigger]).ShouldBe((UsageOutcome.Ok, UsageSurface.Web, UsageActor.ForUser(SeedIds.Users.Joel), "manual"));
        ChangesOf(ritual).ShouldHaveSingleItem();
    }

    [Test]
    public async Task RunNow_OverHttpWhenARunIsLive_ShouldAnswerConflictAndCountNothing()
    {
        var (project, ritual, connection) = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await RitualSeeds.InsertStartedRunAsync(database, ritual, connection, "working");

        using var response = await Api.PostJsonAsync($"api/projects/{project}/rituals/{ritual}/run-now");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        RunStartedOf(project).ShouldBeEmpty();
        ChangesOf(ritual).ShouldBeEmpty();
    }
}

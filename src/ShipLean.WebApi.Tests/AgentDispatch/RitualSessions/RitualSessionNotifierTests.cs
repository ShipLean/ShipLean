using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.AgentDispatch.RitualSessions;

// A ritual's session changes are announced to the ritual (the project's Rituals pages), never to a work item, and a finished one is counted with its mode.
[TestFixture]
public class RitualSessionNotifierTests : RitualSessionFixture
{
    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task NotifyAsync(Guid sessionId, string? endedState = null)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AgentSessionNotifier>().ChangedAsync(sessionId, endedState);
    }

    [Test]
    public async Task Changed_OnARitualSession_ShouldPublishOneRitualChangedAndNoAgentSessionChanged()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);

        await NotifyAsync(run.SessionId);

        Published.OfType<RitualChanged>().Where(e => e.RitualId == run.RitualId).ShouldHaveSingleItem().ProjectId.ShouldBe(run.ProjectId);
        Published.OfType<AgentSessionChanged>().Where(e => e.SessionId == run.SessionId).ShouldBeEmpty();
    }

    [Test]
    public async Task Activity_OnARitualSession_ShouldPublishRitualChanged()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);

        await ReportAsync(run, "thought");

        Published.OfType<RitualChanged>().Where(e => e.RitualId == run.RitualId).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Changed_WhenARitualSessionFinished_ShouldTrackItWithItsMode()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, "completed");

        await NotifyAsync(run.SessionId, "completed");

        var tracked = Recorder.Events.Where(e => e.Name == UsageEventNames.AgentSessionFinished && e.ProjectId == run.ProjectId).ShouldHaveSingleItem();
        tracked.Outcome.ShouldBe(UsageOutcome.Ok);
        tracked.Properties[UsageProps.AgentMode].ShouldBe("ritual");
        tracked.Properties[UsageProps.EndReason].ShouldBe(AgentEndReasons.Unknown);
    }

    [Test]
    public async Task Changed_WhenAWorkItemSessionFinished_ShouldTrackItWithItsMode()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        var sessionId = await new AgentSessionSeeds(item.Id, arranged.ConnectionId!.Value).WithState("failed").InsertAsync(database);

        await NotifyAsync(sessionId, "failed");

        var tracked = Recorder.Events.Where(e => e.Name == UsageEventNames.AgentSessionFinished && e.ProjectId == arranged.Project.Id).ShouldHaveSingleItem();
        tracked.Properties[UsageProps.AgentMode].ShouldBe("implement");
        Published.OfType<AgentSessionChanged>().Where(e => e.SessionId == sessionId).ShouldHaveSingleItem().WorkItemId.ShouldBe(item.Id);
    }
}

using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// What the Agent panel says about automations, on runs arranged by hand. Each test has items of its own.
public class AutomationPanelTests : ApiFixture
{
    [Test]
    public async Task Panel_WhenTheAgentMovedTheItem_ShouldSayFromAndTo()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, item) = await ArrangeItemAsync(database);
        var session = await SessionAsync(database, arranged, item, "completed");
        var resolved = arranged.Resolved;
        await new AutomationRunRows(item).WithStates(arranged.Project.State(WorkItemTypeId.Story, "New"), arranged.Active)
            .Ended("moved").WithClosing("named", "Resolved", resolved).WithSession(session).InsertAsync(database);

        var panel = await PanelAsync(item);

        var shown = panel.Sessions.ShouldHaveSingleItem();
        shown.AutomationResult.ShouldBe(AutomationTexts.Moved("Active", "Resolved"));
        shown.StateLocked.ShouldBeFalse();
        panel.AutomationNotice.ShouldBeNull();
    }

    [Test]
    public async Task Panel_WhenTheAutomationStillRuns_ShouldBeLocked()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, item) = await ArrangeItemAsync(database);
        var session = await SessionAsync(database, arranged, item, "working");
        await new AutomationRunRows(item).WithStatus("running").WithPhase("working").WithSession(session).InsertAsync(database);

        var panel = await PanelAsync(item);

        var shown = panel.Sessions.ShouldHaveSingleItem();
        shown.StateLocked.ShouldBeTrue();
        shown.AutomationResult.ShouldBeNull();
    }

    [Test]
    public async Task Panel_WhenTheLastMoveStartedNoAgent_ShouldSayWhy()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, item) = await ArrangeItemAsync(database);
        await new AutomationRunRows(item).Ended("notStarted").WithBlock("noRepository").InsertAsync(database);

        var panel = await PanelAsync(item);

        panel.AutomationNotice.ShouldBe(AutomationTexts.NotStarted("New", AgentStartBlock.NoRepository));
    }

    [Test]
    public async Task Panel_WhenThereIsNoConnectionAndNoAgentStarted_ShouldStillShowWhy()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api, connection: false);
        var item = (await arranged.CreateItemAsync(Api)).Id;
        await new AutomationRunRows(item).Ended("notStarted").WithBlock("noConnection").InsertAsync(database);

        var panel = await PanelAsync(item);

        panel.Visible.ShouldBeTrue();
        panel.AutomationNotice.ShouldBe(AutomationTexts.NotStarted("New", AgentStartBlock.NoConnection));
    }

    [Test]
    public async Task Panel_WhenTheSessionWasStartedByHand_ShouldHaveNoResultAndNotBeLocked()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, item) = await ArrangeItemAsync(database);
        await SessionAsync(database, arranged, item, "working");

        var panel = await PanelAsync(item);
        var read = await Api.GetAsync<WorkItemDto>($"api/work-items/{item}");

        var shown = panel.Sessions.ShouldHaveSingleItem();
        (shown.StateLocked, shown.AutomationResult, panel.AutomationNotice, read.StateLock).ShouldBe((false, null, null, null));
    }

    private async Task<(AgentDispatchArrange Arranged, Guid Item)> ArrangeItemAsync(NpgsqlConnection database)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        return (arranged, (await arranged.CreateItemAsync(Api)).Id);
    }

    private static Task<Guid> SessionAsync(NpgsqlConnection database, AgentDispatchArrange arranged, Guid item, string state)
        => new AgentSessionSeeds(item, arranged.ConnectionId!.Value).WithState(state).InsertAsync(database);

    private Task<AgentPanelDto> PanelAsync(Guid item) => Api.GetAsync<AgentPanelDto>($"api/work-items/{item}/agent-sessions");
}

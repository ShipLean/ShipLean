using System.Text.Json;
using Dapper;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Agents.GetAgentSession;

// What get_agent_session says about the automation a session ran for, with real rows. Every test arranges its own item.
[TestFixture]
public class AutomationResultTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [Test]
    public async Task GetAgentSession_WhenTheAgentNamedAnUnknownState_ShouldSaySo()
    {
        var key = await ArrangeAsync("completed", run => run.WithClosing("named", "Shipped it").Ended("unknownState"));

        var session = await ReadAsync(key);

        var expected = AutomationTexts.UnknownState("Shipped it", "User Story", "New");
        session.GetProperty("state_locked").GetBoolean().ShouldBeFalse();
        session.GetProperty("automation_result").GetProperty("ok").GetBoolean().ShouldBeFalse();
        session.GetProperty("automation_result").GetProperty("text").GetString().ShouldBe(expected.Text);
    }

    [Test]
    public async Task GetAgentSession_WhenTheAutomationStillHoldsTheState_ShouldSayItIsLockedWithoutAResult()
    {
        var key = await ArrangeAsync("working", run => run.WithStatus("running").WithPhase("working"));

        var session = await ReadAsync(key);

        session.GetProperty("state_locked").GetBoolean().ShouldBeTrue();
        session.TryGetProperty("automation_result", out _).ShouldBeFalse();
    }

    private async Task<string> ArrangeAsync(string sessionState, Func<AutomationRunRows, AutomationRunRows> arrangeRun)
    {
        await using var database = await OpenDatabaseAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").InsertAsync(database);
        var connection = await AgentSessionSeeds.InsertConnectionAsync(database);
        var session = await new AgentSessionSeeds(item, connection).WithState(sessionState).InsertAsync(database);
        await arrangeRun(new AutomationRunRows(item).WithSession(session)).InsertAsync(database);
        return await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @item", new { item });
    }

    private async Task<JsonElement> ReadAsync(string key)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "get_agent_session", $$"""{"item":"{{key}}"}""");
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured().GetProperty("session");
    }
}

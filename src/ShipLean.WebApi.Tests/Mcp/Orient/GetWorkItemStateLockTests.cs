using System.Globalization;
using System.Text.Json;
using Dapper;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Orient;

// The state lock as get_work_item shows it, with real rows. Every test arranges its own item.
[TestFixture]
public class GetWorkItemStateLockTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [Test]
    public async Task GetWorkItem_WhenLocked_ShouldShowTheLockInUtc()
    {
        // A whole second a minute ago: still inside the hold, and Postgres gives it back unchanged.
        var claimedAt = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() - 60);
        Guid item;
        Guid session;
        string key;
        string agent;
        await using (var database = await OpenDatabaseAsync())
        {
            (item, key) = await ArrangeItemAsync(database);
            var connection = await AgentSessionSeeds.InsertConnectionAsync(database);
            agent = await database.QuerySingleAsync<string>("SELECT name FROM agent_connection WHERE id = @connection", new { connection });
            session = await new AgentSessionSeeds(item, connection).WithState("working").InsertAsync(database);
            await new AutomationRunRows(item).WithStatus("running").WithPhase("working").WithSession(session).WithClaimedAt(claimedAt).InsertAsync(database);
        }

        var result = await GetAsync(key);

        var held = result.GetProperty("state_lock");
        held.GetProperty("agent").GetString().ShouldBe(agent);
        held.GetProperty("phase").GetString().ShouldBe("working");
        held.GetProperty("since").GetString().ShouldBe(claimedAt.ToString("O", CultureInfo.InvariantCulture));
        held.GetProperty("session").GetGuid().ShouldBe(session);
        var line = result.GetProperty("agent_sessions").EnumerateArray().Single();
        line.GetProperty("state_locked").GetBoolean().ShouldBeTrue();
        line.TryGetProperty("automation_result", out _).ShouldBeFalse();
    }

    [Test]
    public async Task GetWorkItem_WhenTheAgentHasNoSessionYet_ShouldShowANullSession()
    {
        string key;
        await using (var database = await OpenDatabaseAsync())
        {
            (var item, key) = await ArrangeItemAsync(database);
            await new AutomationRunRows(item).InsertAsync(database);
        }

        var held = (await GetAsync(key)).GetProperty("state_lock");

        held.GetProperty("phase").GetString().ShouldBe("starting");
        held.GetProperty("session").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task GetWorkItem_WhenNotLocked_ShouldShowNull()
    {
        string key;
        await using (var database = await OpenDatabaseAsync())
        {
            (var item, key) = await ArrangeItemAsync(database);
            var connection = await AgentSessionSeeds.InsertConnectionAsync(database);
            await new AgentSessionSeeds(item, connection).InsertAsync(database);
        }

        var result = await GetAsync(key);

        result.GetProperty("state_lock").ValueKind.ShouldBe(JsonValueKind.Null);
        var line = result.GetProperty("agent_sessions").EnumerateArray().Single();
        line.GetProperty("state_locked").GetBoolean().ShouldBeFalse();
        line.TryGetProperty("automation_result", out _).ShouldBeFalse();
    }

    [Test]
    public async Task GetWorkItem_WhenAnAutomationHasFinished_ShouldShowItsResultOnTheSession()
    {
        string key;
        await using (var database = await OpenDatabaseAsync())
        {
            (var item, key) = await ArrangeItemAsync(database);
            var connection = await AgentSessionSeeds.InsertConnectionAsync(database);
            var session = await new AgentSessionSeeds(item, connection).InsertAsync(database);
            await new AutomationRunRows(item).WithSession(session).Ended().InsertAsync(database);
        }

        var line = (await GetAsync(key)).GetProperty("agent_sessions").EnumerateArray().Single();

        var expected = AutomationTexts.NoneNamed("New");
        line.GetProperty("state_locked").GetBoolean().ShouldBeFalse();
        line.GetProperty("automation_result").GetProperty("ok").GetBoolean().ShouldBe(expected.Ok);
        line.GetProperty("automation_result").GetProperty("text").GetString().ShouldBe(expected.Text);
    }

    private static async Task<(Guid Id, string Key)> ArrangeItemAsync(Npgsql.NpgsqlConnection database)
    {
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").InsertAsync(database);
        return (id, await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    private async Task<JsonElement> GetAsync(string key)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "get_work_item", $$"""{"key":"{{key}}"}""");
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }
}

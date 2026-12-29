using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// Many writers at once against the real lock, subscriber, starter and settler. A test also asks for each claimed run to be
// started itself (starting twice is safe), so it knows the session is there without waiting on the clock.
[TestFixture]
public class AutomationStormTests : ApiFixture
{
    private const int Storm = 20;

    private IAutomationStarter Starter => Host.Services.GetRequiredService<IAutomationStarter>();

    [Test]
    public async Task AutomationStorm_WhenTwentyMovesArriveAtOnce_ShouldOpenOneSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);

        var clicks = await Task.WhenAll(Enumerable.Range(0, Storm).Select(_ => TryMoveAsync(item.Id, item.Revision, arranged.Active)));
        await Task.WhenAll(Enumerable.Range(0, Storm).Select(_ => Starter.StartForItemAsync(item.Id)));
        var revision = await database.ExecuteScalarAsync<int>("SELECT revision FROM work_item WHERE id = @Id", new { item.Id });
        // A second wave that has read the item as it is now: only the lock stands in its way.
        var others = await Task.WhenAll(Enumerable.Range(0, Storm).Select(_ => TryMoveAsync(item.Id, revision, arranged.Resolved)));

        clicks.Count(c => c.Status == HttpStatusCode.OK).ShouldBe(1);
        clicks.Count(c => c.Status == HttpStatusCode.Conflict).ShouldBe(Storm - 1);
        others.ShouldAllBe(o => o.Status == HttpStatusCode.Conflict && o.Code == "state_locked");
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem();
        (await AgentDispatchArrange.DeliveriesAsync(database, item.Id)).ShouldHaveSingleItem();
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM automation_run WHERE work_item_id = @Id", new { item.Id })).ShouldBe(1);
    }

    [Test]
    public async Task AutomationStorm_WhenTwoAutomationsPointAtEachOther_ShouldStopAtTheLimit()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Resolved);
        var items = new List<Guid>();
        for (var i = 0; i < Storm; i++)
        {
            var item = await arranged.CreateItemAsync(Api);
            await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
            items.Add(item.Id);
        }

        await StartAllAsync(items);
        var answered = 0;
        // One round past the three that may run, so a fourth would be answered and counted.
        for (var round = 0; round < 4; round++)
        {
            var live = (await database.QueryAsync<(Guid Session, Guid State)>(
                """
                SELECT s.id, w.state_id FROM agent_session s JOIN work_item w ON w.id = s.work_item_id
                WHERE s.work_item_id = ANY(@ids) AND s.state IN ('submitted', 'working', 'inputRequired')
                """,
                new { ids = items.ToArray() })).ToList();
            // Each names the state whose automation is the other one.
            await Task.WhenAll(live.Select(l => RespondAsync(arranged, l.Session, l.State == arranged.Active ? "Resolved" : "Active")));
            await StartAllAsync(items);
            answered += live.Count;
        }

        answered.ShouldBe(3 * Storm);
        var sessions = await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_session WHERE work_item_id = ANY(@ids)", new { ids = items.ToArray() });
        sessions.ShouldBe(3 * Storm);
        var ends = await database.QueryAsync<(Guid State, int Depth, string? Stopped, int Open)>(
            """
            SELECT w.state_id, max(r.chain_depth), max(r.chain_stopped), count(*) FILTER (WHERE r.ended_at IS NULL)::int
            FROM work_item w JOIN automation_run r ON r.work_item_id = w.id WHERE w.id = ANY(@ids) GROUP BY w.id, w.state_id
            """,
            new { ids = items.ToArray() });
        // Active, Resolved, Active, and the third answer's move to Resolved starts no fourth.
        ends.ShouldBe(Enumerable.Repeat((arranged.Resolved, 3, (string?)"limit", 0), Storm));
    }

    private Task StartAllAsync(IEnumerable<Guid> items) => Task.WhenAll(items.Select(id => Starter.StartForItemAsync(id)));

    private async Task RespondAsync(AgentDispatchArrange arranged, Guid session, string state)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(arranged.ConnectionId!.Value, "Relay"),
            new AgentActivityCreate(session, "response", $"Done.\n\n```shiplean-state\n{state}\n```", null, null, null, false, null, null));
    }

    private async Task<(HttpStatusCode Status, string? Code)> TryMoveAsync(Guid id, int revision, Guid stateId)
    {
        using var response = await Api.PatchJsonAsync($"api/work-items/{id}", new JsonObject
        {
            ["expectedRevision"] = revision,
            ["changes"] = new JsonObject { ["state"] = new JsonObject { ["value"] = stateId } },
        });
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        return (response.StatusCode, body["code"]?.GetValue<string>());
    }
}

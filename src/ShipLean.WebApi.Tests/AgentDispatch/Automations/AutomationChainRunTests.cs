using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// Chains through the real lock, starter and settler: a person moves once, then each agent's closing block names the next state.
// The host's subscriber is removed, so a test starts each claimed run itself.
[TestFixture]
public class AutomationChainRunTests : ApiFixture
{
    private Guid _itemId;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
        services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AgentDispatchSubscriber)));

    [Test]
    public async Task Chain_WhenThreeRanInARow_ShouldMoveOnAndStartNoFourth()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var fresh = arranged.Project.State(WorkItemTypeId.Story, "New");
        var closed = arranged.Project.State(WorkItemTypeId.Story, "Closed");
        foreach (var to in new[] { arranged.Active, arranged.Resolved, closed, fresh })
        {
            await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, to);
        }

        await PersonMovesAsync(arranged, arranged.Active);
        foreach (var next in new[] { "Resolved", "Closed", "New" })
        {
            await RunAgentAsync(database, arranged, next);
        }

        (await StateOfAsync(database)).ShouldBe(fresh);
        var runs = await RunsAsync(database);
        runs.Select(r => (r.ChainDepth, r.EndReason, r.ChainStopped)).ShouldBe([(1, "moved", null), (2, "moved", null), (3, "moved", "limit")]);
        (await ResultAsync(runs[2])).ShouldBe(AutomationTexts.WithChain(AutomationTexts.Moved("Closed", "New"), AutomationTexts.ChainLimit));
    }

    // An automation's To is the state its run leaves the item in, so it can only match again when someone changed it meanwhile.
    [Test]
    public async Task Chain_WhenTheSameAutomationWouldRunAgain_ShouldMoveOnAndStartNoAgent()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var transition = await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        await PersonMovesAsync(arranged, arranged.Active);
        await RetargetAsync(database, arranged, transition.Id, new StateRefJson(arranged.Resolved, "Resolved"));

        await RunAgentAsync(database, arranged, "Resolved");

        (await StateOfAsync(database)).ShouldBe(arranged.Resolved);
        var run = (await RunsAsync(database)).ShouldHaveSingleItem();
        (run.EndReason, run.ChainStopped).ShouldBe(("moved", "repeat"));
        (await ResultAsync(run)).ShouldBe(AutomationTexts.WithChain(AutomationTexts.Moved("Active", "Resolved"), AutomationTexts.ChainRepeat));
    }

    private async Task PersonMovesAsync(AgentDispatchArrange arranged, Guid stateId)
    {
        var (id, _, revision) = await arranged.CreateItemAsync(Api);
        _itemId = id;
        await AgentDispatchArrange.MoveAsync(Api, id, revision, stateId);
    }

    // Starts the claimed run's agent, which answers at once with a closing block that names the next state.
    private async Task RunAgentAsync(NpgsqlConnection database, AgentDispatchArrange arranged, string next)
    {
        await Host.Services.GetRequiredService<IAutomationStarter>().StartForItemAsync(_itemId);
        var session = await database.ExecuteScalarAsync<Guid>(
            "SELECT session_id FROM automation_run WHERE work_item_id = @_itemId AND ended_at IS NULL", new { _itemId });
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(arranged.ConnectionId!.Value, "Relay"),
            new AgentActivityCreate(session, "response", $"Done.\n\n```shiplean-state\n{next}\n```", null, null, null, false, null, null));
    }

    private static async Task RetargetAsync(NpgsqlConnection database, AgentDispatchArrange arranged, string transitionId, StateRefJson to)
    {
        var json = await database.ExecuteScalarAsync<string>(
            "SELECT settings::text FROM board WHERE project_id = @id AND level = 'stories'", new { id = arranged.Project.Id });
        var settings = JsonSerializer.Deserialize<BoardSettingsJson>(json!, PersistedJson.Options)!;
        settings = settings with { Transitions = [.. settings.Transitions.Select(t => t.Id == transitionId ? t with { To = to } : t)] };
        await database.ExecuteAsync(
            "UPDATE board SET settings = @settings::jsonb WHERE project_id = @id AND level = 'stories'",
            new { id = arranged.Project.Id, settings = JsonSerializer.Serialize(settings, PersistedJson.Options) });
    }

    // What the session's page shows about the run.
    private async Task<AutomationResultDto?> ResultAsync(Run run)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var views = await scope.ServiceProvider.GetRequiredService<IStateLockReads>().ForSessionsAsync([run.SessionId]);
        return views[run.SessionId].Result;
    }

    private Task<Guid> StateOfAsync(NpgsqlConnection database)
        => database.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @_itemId", new { _itemId });

    private async Task<IReadOnlyList<Run>> RunsAsync(NpgsqlConnection database)
        => [.. await database.QueryAsync<Run>(
            """
            SELECT session_id AS sessionId, chain_depth AS chainDepth, end_reason AS endReason, chain_stopped AS chainStopped
            FROM automation_run WHERE work_item_id = @_itemId ORDER BY chain_depth
            """,
            new { _itemId })];

    private sealed record Run(Guid SessionId, int ChainDepth, string? EndReason, string? ChainStopped);
}

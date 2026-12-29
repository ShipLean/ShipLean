using System.Data.Common;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Contracts;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.Mcp;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// The lock over the real app. The host's subscriber is removed, so a claimed run is started only when a test starts it.
[TestFixture]
public class StateLockTests : ApiFixture
{
    private Item _item;

    private IAutomationStarter Starter => Host.Services.GetRequiredService<IAutomationStarter>();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
        services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AgentDispatchSubscriber)));

    // An item in New, and an automation from any state into Active.
    private async Task<AgentDispatchArrange> ArrangeAsync(NpgsqlConnection database)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var (id, key, revision) = await arranged.CreateItemAsync(Api);
        _item = new Item(id, key, revision);
        return arranged;
    }

    // Moves the item into Active and starts the claimed agent.
    private async Task<int> MoveAndStartAsync(AgentDispatchArrange arranged)
    {
        var moved = await AgentDispatchArrange.MoveAsync(Api, _item.Id, _item.Revision, arranged.Active);
        await Starter.StartForItemAsync(_item.Id);
        return moved.Revision;
    }

    [Test]
    public async Task Move_WhenAnAutomationRuns_ShouldRefuseTheNextStateChangeWithStateLocked()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var revision = await MoveAndStartAsync(arranged);

        using var response = await PatchAsync(revision, State(arranged.Resolved));

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        (response.StatusCode, body["code"]!.GetValue<string>()).ShouldBe((HttpStatusCode.Conflict, "state_locked"));
        body["error"]!.GetValue<string>().ShouldStartWith($"{_item.Key} stays in Active: Relay ");
        (await StateOfAsync(database)).ShouldBe(arranged.Active);
    }

    [Test]
    public async Task Move_WhenAnAutomationRuns_ShouldStillSaveOtherFieldsAndAReorder()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var other = await arranged.CreateItemAsync(Api);
        var revision = await MoveAndStartAsync(arranged);

        using var renamed = await PatchAsync(revision, Title("Renamed"));
        renamed.StatusCode.ShouldBe(HttpStatusCode.OK, await renamed.Content.ReadAsStringAsync());
        using var reordered = await Api.PostJsonAsync($"api/work-items/{_item.Id}/reorder", new { expectedRevision = revision + 1, beforeItemId = other.Id });

        reordered.StatusCode.ShouldBe(HttpStatusCode.OK, await reordered.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Remove_WhenAnAutomationRuns_ShouldBeRefused()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var revision = await MoveAndStartAsync(arranged);

        using var response = await Api.PostJsonAsync($"api/work-items/{_item.Id}/remove", new { expectedRevision = revision });

        var text = await response.Content.ReadAsStringAsync();
        (response.StatusCode, text.Contains("state_locked", StringComparison.Ordinal)).ShouldBe((HttpStatusCode.Conflict, true), text);
        (await StateOfAsync(database)).ShouldBe(arranged.Active);
    }

    [Test]
    public async Task Patch_WhenStateAndTitleAreSentTogether_ShouldWriteNeither()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var revision = await MoveAndStartAsync(arranged);
        var changes = State(arranged.Resolved);
        changes["title"] = new JsonObject { ["value"] = "Renamed" };

        using var response = await PatchAsync(revision, changes);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var row = await database.QuerySingleAsync<(string Title, int Revision, Guid State)>(
            "SELECT title, revision, state_id FROM work_item WHERE id = @Id", new { _item.Id });
        row.ShouldBe(("Add the thing", revision, arranged.Active));
    }

    [Test]
    public async Task Move_WhenTwoPeopleMoveAtOnce_ShouldStartOneAgentAndRefuseTheOther()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Resolved);

        var responses = await Task.WhenAll(PatchAsync(_item.Revision, State(arranged.Active)), PatchAsync(_item.Revision, State(arranged.Resolved)));
        responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        // The loser was refused for its old revision. Trying again with the new one, before any start, meets the lock.
        var won = await StateOfAsync(database);
        var revision = await database.ExecuteScalarAsync<int>("SELECT revision FROM work_item WHERE id = @Id", new { _item.Id });
        using var again = await PatchAsync(revision, State(won == arranged.Active ? arranged.Resolved : arranged.Active));
        await Starter.StartForItemAsync(_item.Id);

        var body = JsonNode.Parse(await again.Content.ReadAsStringAsync())!;
        (again.StatusCode, body["code"]?.GetValue<string>()).ShouldBe((HttpStatusCode.Conflict, "state_locked"));
        (await StateOfAsync(database)).ShouldBe(won);
        (await RunsAsync(database)).Count.ShouldBe(1);
        (await AgentDispatchArrange.SessionsAsync(database, _item.Id)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Move_WhenOneOfSeveralFromsMatches_ShouldStartTheAgent()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var resolved = new StateRefJson(arranged.Resolved, "Resolved");
        var fresh = new StateRefJson(arranged.Project.State(WorkItemTypeId.Story, "New"), "New");
        var transition = await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, arranged.Resolved, arranged.Active);
        await SetFromsAsync(database, arranged, transition.Id, [resolved, fresh]);
        var (id, key, revision) = await arranged.CreateItemAsync(Api);
        _item = new Item(id, key, revision);

        await MoveAndStartAsync(arranged);

        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, id)).ShouldHaveSingleItem();
        var prompt = AgentDispatchArrange.BodyOf(delivery)["promptContext"]!.GetValue<string>();
        // The state the item really left, not the first of the list.
        prompt.ShouldContain("<state from=\"New\" to=\"Active\"/>");
        (await database.ExecuteScalarAsync<Guid>("SELECT from_state_id FROM automation_run WHERE work_item_id = @id", new { id }))
            .ShouldBe(fresh.StateId);
    }

    [TestCase("UPDATE agent_session SET state = 'completed', ended_at = now() WHERE work_item_id = @Id")]
    [TestCase("UPDATE automation_run SET status = 'claimed', session_id = NULL, claimed_at = claimed_at - interval '6 minutes' WHERE work_item_id = @Id")]
    [TestCase("UPDATE automation_run SET lock_until = claimed_at - interval '1 minute' WHERE work_item_id = @Id")]
    public async Task Move_WhenTheRunIsALeftover_ShouldBeAllowed(string leave)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var revision = await MoveAndStartAsync(arranged);
        await database.ExecuteAsync(leave, new { _item.Id });

        using var response = await PatchAsync(revision, State(arranged.Resolved));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var run = (await RunsAsync(database)).ShouldHaveSingleItem();
        (run.Status, run.EndReason, run.NextStateId).ShouldBe(("ended", "overtaken", null));
    }

    [TestCase("agent")]
    [TestCase("webhook")]
    [TestCase("bulk")]
    [TestCase("import")]
    public async Task Move_WhenAnAgentAWebhookABulkWriteOrAnImportMoves_ShouldClaimNothing(string source)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        await using var scope = Host.Services.CreateAsyncScope();
        var agent = new SettableCurrentAgent();
        if (source is "agent")
        {
            agent.ActAs("Claude Code", "claude.ai", true);
        }

        var store = ActivatorUtilities.CreateInstance<WorkItemStore>(scope.ServiceProvider, new FixedCurrentUser(SeedIds.Users.Joel), agent);
        var options = source switch
        {
            "webhook" => WriteOptions.FromWebhook("GitHub acme/api#12"),
            "bulk" => WriteOptions.User with { Bulk = true },
            "import" => new WriteOptions(null, RevisionOrigin.Jira),
            _ => WriteOptions.User,
        };

        await store.PatchAsync(_item.Id, new WorkItemPatch(_item.Revision, new WorkItemChanges { State = new(arranged.Active) }), options);

        (await StateOfAsync(database)).ShouldBe(arranged.Active);
        (await RunsAsync(database)).ShouldBeEmpty();
    }

    [Test]
    public async Task Move_WhenStopWasRequestedButNotConfirmed_ShouldMoveAndStartNoAutomation()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Resolved);
        var revision = await MoveAndStartAsync(arranged);
        await database.ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE work_item_id = @Id", new { _item.Id });

        using var response = await PatchAsync(revision, State(arranged.Resolved));

        // Before any start: the move itself says why, and holds nothing.
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var runs = await RunsAsync(database);
        runs.Select(r => (r.Status, r.EndReason, r.Block)).ShouldBe([("ended", "overtaken", null), ("ended", "notStarted", "liveSession")]);
        (await AgentDispatchArrange.SessionsAsync(database, _item.Id)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Move_WhenADesignSessionIsLive_ShouldStillClaim()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        var design = await new AgentSessionSeeds(_item.Id, arranged.ConnectionId!.Value).WithState("working").InsertAsync(database);
        await database.ExecuteAsync("UPDATE agent_session SET mode = 'design', design_name = 'board' WHERE id = @design", new { design });

        await AgentDispatchArrange.MoveAsync(Api, _item.Id, _item.Revision, arranged.Active);

        var run = (await RunsAsync(database)).ShouldHaveSingleItem();
        (run.Status, run.Block).ShouldBe(("claimed", null));
    }

    [Test]
    public async Task Move_WhenTheAutomationNamesNoConnection_ShouldKeepTheProjectsOnTheRun()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);

        await AgentDispatchArrange.MoveAsync(Api, _item.Id, _item.Revision, arranged.Active);

        var stored = await database.ExecuteScalarAsync<Guid?>("SELECT connection_id FROM automation_run WHERE work_item_id = @Id", new { _item.Id });
        stored.ShouldBe(arranged.ConnectionId);
    }

    [Test]
    public async Task Move_WhenItClaimsARun_ShouldSayTheStateIsLocked()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await ArrangeAsync(database);
        using var events = new AutomationReleaseTests.EventTap(Host.Services.GetRequiredService<IProjectEvents>());

        await AgentDispatchArrange.MoveAsync(Api, _item.Id, _item.Revision, arranged.Active);

        var changed = (await events.DrainAsync()).OfType<StateLockChanged>().Where(e => e.WorkItemId == _item.Id).ShouldHaveSingleItem();
        changed.Locked.ShouldBeTrue();
    }

    [Test]
    public async Task AutomationMove_WhenAllowed_ShouldClaimTheNextWithItsDepth()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, first, _) = await ArrangeRunAsync(database);

        await AutomationMoveAsync(database, first, arranged.Resolved);

        var runs = await RunsAsync(database);
        runs.Select(r => (r.Status, r.EndReason, r.ChainDepth, r.ParentRunId, r.NextStateId))
            .ShouldBe([("ended", "moved", 1, null, arranged.Resolved), ("claimed", null, 2, first, null)]);
    }

    [Test]
    public async Task AutomationMove_WhenThreeRanInARow_ShouldMoveAndClaimNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, first, _) = await ArrangeRunAsync(database);
        await database.ExecuteAsync("UPDATE automation_run SET chain_depth = 3 WHERE id = @first", new { first });

        await AutomationMoveAsync(database, first, arranged.Resolved);

        (await StateOfAsync(database)).ShouldBe(arranged.Resolved);
        var run = (await RunsAsync(database)).ShouldHaveSingleItem();
        (run.EndReason, run.ChainStopped, run.NextStateId).ShouldBe(("moved", "limit", arranged.Resolved));
    }

    [Test]
    public async Task AutomationMove_WhenTheSameAutomationJustRan_ShouldMoveAndClaimNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, first, next) = await ArrangeRunAsync(database);
        await database.ExecuteAsync("UPDATE automation_run SET transition_id = @next WHERE id = @first", new { next, first });

        await AutomationMoveAsync(database, first, arranged.Resolved);

        (await StateOfAsync(database)).ShouldBe(arranged.Resolved);
        var run = (await RunsAsync(database)).ShouldHaveSingleItem();
        (run.EndReason, run.ChainStopped).ShouldBe(("moved", "repeat"));
    }

    // A person's move has claimed a run for the Active automation, and a second automation waits on Resolved.
    private async Task<(AgentDispatchArrange Arranged, Guid RunId, string NextTransitionId)> ArrangeRunAsync(NpgsqlConnection database)
    {
        var arranged = await ArrangeAsync(database);
        var next = await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Resolved);
        await AgentDispatchArrange.MoveAsync(Api, _item.Id, _item.Revision, arranged.Active);
        return (arranged, (await RunsAsync(database)).ShouldHaveSingleItem().Id, next.Id);
    }

    private async Task AutomationMoveAsync(NpgsqlConnection database, Guid runId, Guid stateId)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var revision = await database.ExecuteScalarAsync<int>("SELECT revision FROM work_item WHERE id = @Id", new { _item.Id });
        await scope.ServiceProvider.GetRequiredService<IWorkItemStore>().PatchAsync(
            _item.Id, new WorkItemPatch(revision, new WorkItemChanges { State = new(stateId) }), WriteOptions.FromAutomation(runId, SeedIds.Users.Joel, "Claude"));
    }

    private static async Task SetFromsAsync(NpgsqlConnection database, AgentDispatchArrange arranged, string transitionId, IReadOnlyList<StateRefJson> froms)
    {
        var json = await database.ExecuteScalarAsync<string>(
            "SELECT settings::text FROM board WHERE project_id = @id AND level = 'stories'", new { id = arranged.Project.Id });
        var settings = JsonSerializer.Deserialize<BoardSettingsJson>(json!, PersistedJson.Options)!;
        settings = settings with { Transitions = [.. settings.Transitions.Select(t => t.Id == transitionId ? t with { Froms = froms } : t)] };
        await database.ExecuteAsync(
            "UPDATE board SET settings = @settings::jsonb WHERE project_id = @id AND level = 'stories'",
            new { id = arranged.Project.Id, settings = JsonSerializer.Serialize(settings, PersistedJson.Options) });
    }

    private static JsonObject State(Guid stateId) => new() { ["state"] = new JsonObject { ["value"] = stateId } };

    private static JsonObject Title(string title) => new() { ["title"] = new JsonObject { ["value"] = title } };

    private Task<HttpResponseMessage> PatchAsync(int revision, JsonObject changes)
        => Api.PatchJsonAsync($"api/work-items/{_item.Id}", new JsonObject { ["expectedRevision"] = revision, ["changes"] = changes });

    private Task<Guid> StateOfAsync(NpgsqlConnection database)
        => database.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @Id", new { _item.Id });

    private async Task<IReadOnlyList<Run>> RunsAsync(NpgsqlConnection database)
        => [.. await database.QueryAsync<Run>(
            """
            SELECT id, status, end_reason AS endReason, block, chain_depth AS chainDepth, parent_run_id AS parentRunId,
                   next_state_id AS nextStateId, chain_stopped AS chainStopped
            FROM automation_run WHERE work_item_id = @Id ORDER BY claimed_at, chain_depth
            """,
            new { _item.Id })];

    private readonly record struct Item(Guid Id, string Key, int Revision);

    private sealed record Run(
        Guid Id, string Status, string? EndReason, string? Block, int ChainDepth, Guid? ParentRunId, Guid? NextStateId, string? ChainStopped);
}

using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Plans;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Work;

// The tools that change a state, on items a board automation holds: the refusal, the way out it names, and that nothing of the
// refused call is written. Every test arranges its own item and run.
[TestFixture]
public class StateLockedToolTests : McpFixture
{
    private const string OtherSessionWayOut = " Nothing was written. Leave the state out, or try again when the agent is done.";

    // A person's token does not say which agent is calling, and it may be the one that holds the state.
    private const string PersonTokenWayOut = OtherSessionWayOut + " If you are that agent, end your final message with a shiplean-state block that names the next state instead.";
    private const string RunningAgentWayOut = " You are the agent working on it: end your final message with a shiplean-state block that names the next state.";

    protected override bool WithProbeTools => false;

    [Test]
    public async Task UpdateProgress_WhenTheStateIsLocked_ShouldRefuseWithStateLockedAndTheWayOut()
    {
        var (item, key) = await ArrangeLockedAsync("story");

        var reply = await CallAsync("update_progress", $$"""{"item":"{{key}}","state":"Active"}""");

        var (code, message) = Error(reply);
        code.ShouldBe(ApiErrorCodes.StateLocked);
        message.ShouldStartWith($"{key} stays in New: ");
        message.ShouldEndWith(PersonTokenWayOut);
        message.ShouldNotContain(RunningAgentWayOut);
        (await StoredAsync(item)).State.ShouldBe("New");
    }

    [Test]
    public async Task UpdateProgress_WhenTheRunningAgentMovesItsOwnItem_ShouldPointItAtTheClosingBlock()
    {
        var (item, key) = await ArrangeStoryAsync();
        var session = await ArrangeSessionAsync(item);
        await ArrangeRunAsync(item, session);

        var reply = await CallAsync("update_progress", $$"""{"item":"{{key}}","state":"Active"}""", await SessionTokenAsync(session));

        var (code, message) = Error(reply);
        code.ShouldBe(ApiErrorCodes.StateLocked);
        message.ShouldEndWith(RunningAgentWayOut);
        message.ShouldNotContain(OtherSessionWayOut);
        (await StoredAsync(item)).State.ShouldBe("New");
    }

    // The agent working on the Feature tries to move its story, which another run holds.
    [Test]
    public async Task UpdateProgress_WhenAnotherSessionsAgentMovesTheItem_ShouldTellItToLeaveTheStateOut()
    {
        var (feature, _) = await ArrangeStoryAsync("feature");
        var (story, key) = await ArrangeStoryAsync(parent: feature);
        await ArrangeRunAsync(story, await ArrangeSessionAsync(story));
        var other = await ArrangeSessionAsync(feature);

        var reply = await CallAsync("update_progress", $$"""{"item":"{{key}}","state":"Active"}""", await SessionTokenAsync(other));

        var (code, message) = Error(reply);
        code.ShouldBe(ApiErrorCodes.StateLocked);
        message.ShouldEndWith(OtherSessionWayOut);
        message.ShouldNotContain(RunningAgentWayOut);
    }

    [Test]
    public async Task UpdateProgress_WhenStateAndCommentAreSent_ShouldWriteNeither()
    {
        var (item, key) = await ArrangeLockedAsync("story");
        var before = await StoredAsync(item);

        var reply = await CallAsync("update_progress", $$"""{"item":"{{key}}","state":"Active","note":"Done.","link_url":"https://example.test/pr/1","points":5}""");

        Error(reply).Code.ShouldBe(ApiErrorCodes.StateLocked);
        (await StoredAsync(item)).ShouldBe(before);
    }

    [Test]
    public async Task UpdateProgress_WhenNoStateIsSentForALockedItem_ShouldWrite()
    {
        var (item, key) = await ArrangeLockedAsync("story");

        var reply = await CallAsync("update_progress", $$"""{"item":"{{key}}","note":"Still on it.","points":5}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var after = await StoredAsync(item);
        after.Points.ShouldBe(5);
        after.Comments.ShouldBe(1);
    }

    // Taking the story would move it from New to Active and assign it, in one write.
    [Test]
    public async Task PickUp_WhenTheStateIsLocked_ShouldWriteNothing()
    {
        var (item, key) = await ArrangeLockedAsync("story");
        var before = await StoredAsync(item);

        var reply = await CallAsync("pick_up", $$"""{"item":"{{key}}"}""");

        var (code, message) = Error(reply);
        code.ShouldBe(ApiErrorCodes.StateLocked);
        message.ShouldEndWith(PersonTokenWayOut);
        (await StoredAsync(item)).ShouldBe(before);
    }

    [Test]
    public async Task HandBack_WhenTheStateIsLocked_ShouldWriteNeitherTheMoveNorTheNote()
    {
        var (item, key) = await ArrangeStoryAsync(state: "Active");
        await ArrangeRunAsync(item, null);
        var before = await StoredAsync(item);

        var reply = await CallAsync("hand_back", $$"""{"item":"{{key}}","note":"Too big."}""");

        var (code, message) = Error(reply);
        code.ShouldBe(ApiErrorCodes.StateLocked);
        message.ShouldEndWith(PersonTokenWayOut);
        (await StoredAsync(item)).ShouldBe(before);
    }

    [Test]
    public async Task SetStatus_WhenTheStateIsLocked_ShouldRefuseAndKeepTheStatus()
    {
        var (feature, key) = await ArrangeLockedAsync("feature");
        var before = await StoredAsync(feature);

        var reply = await CallAsync("set_status", $$"""{"feature":"{{key}}","status":"Shipping.","state":"Active"}""");

        var (code, message) = Error(reply);
        code.ShouldBe(ApiErrorCodes.StateLocked);
        message.ShouldEndWith(PersonTokenWayOut);
        (await StoredAsync(feature)).ShouldBe(before);
    }

    [Test]
    public async Task SetStatus_WhenNoStateIsSent_ShouldWrite()
    {
        var (feature, key) = await ArrangeLockedAsync("feature");

        var reply = await CallAsync("set_status", $$"""{"feature":"{{key}}","status":"Shipping."}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        (await StoredAsync(feature)).Status.ShouldBe("Shipping.");
    }

    [Test]
    public async Task ReportTask_WhenTheStateIsLocked_ShouldPassTheRefusalThrough()
    {
        Host.ActAs(SeedIds.Users.Joel);
        var plan = PlanFixture.FeatureEditor;
        var keys = await PlanTreeSeed.SeedAsync(Host.Services, SeedIds.Projects.Ship, plan);
        var key = keys.Tasks[plan.Stories[0].Tasks[0].Title];
        Guid task;
        await using (var database = await OpenDatabaseAsync())
        {
            task = await database.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @key", new { key });
        }

        await ArrangeRunAsync(task, null);
        var before = await StoredAsync(task);

        var reply = await CallAsync("report_task", $$"""{"item":"{{key}}","status":"done","tests_run":["shiplean-test - 1 pass, 0 fail - 1 s"]}""");

        var (code, message) = Error(reply);
        code.ShouldBe(ApiErrorCodes.StateLocked);
        message.ShouldEndWith(PersonTokenWayOut);
        (await StoredAsync(task)).ShouldBe(before);
    }

    // Removing a state moves every item in it in one write, so one locked item refuses them all.
    [Test]
    public async Task UpdateProjectSettings_WhenARemovedStateHoldsALockedItem_ShouldPassTheRefusalThrough()
    {
        ArrangedProject project;
        Guid locked;
        Guid free;
        await using (var database = await OpenDatabaseAsync())
        {
            project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin));
            locked = await new WorkItemBuilder(project.Id).WithState(project.State(WorkItemTypeId.Story, "Resolved")).InsertAsync(database);
            free = await new WorkItemBuilder(project.Id).WithState(project.State(WorkItemTypeId.Story, "Resolved")).InsertAsync(database);
        }

        var bearer = await TokenAsync(TestUser.Joel, ReadWritePlan);
        var arguments = $$"""{"project":"{{project.Key}}","states":{"remove":[{"type":"story","name":"Resolved","move_items_to":"Active"}]}""";
        var preview = await CallAsync("update_project_settings", arguments + "}", bearer);
        await ArrangeRunAsync(locked, null);

        var reply = preview.IsToolError()
            ? preview
            : await CallAsync("update_project_settings", $$"""{{arguments}},"plan":"{{preview.Structured().GetProperty("plan").GetString()}}"}""", bearer);

        preview.IsToolError().ShouldBeFalse(preview.Body);
        Error(reply).Code.ShouldBe(ApiErrorCodes.StateLocked);
        (await StoredAsync(locked)).State.ShouldBe("Resolved");
        (await StoredAsync(free)).State.ShouldBe("Resolved");
    }

    private async Task<McpReply> CallAsync(string tool, string arguments, string? bearer = null)
        => await CallToolAsync(bearer ?? await TokenAsync(TestUser.Joel, ReadWrite), tool, arguments);

    private static (string Code, string Message) Error(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.GetProperty("message").GetString()!);
    }

    private async Task<(Guid Id, string Key)> ArrangeStoryAsync(string type = "story", Guid? parent = null, string? state = null)
    {
        await using var database = await OpenDatabaseAsync();
        var builder = new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).WithPoints(1);
        if (parent is { } parentId)
        {
            builder.WithParent(parentId);
        }

        if (state is not null)
        {
            builder.WithStateNamed(state);
        }

        var id = await builder.InsertAsync(database);
        return (id, await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    // Held by a run that has just been claimed, so it has no session yet.
    private async Task<(Guid Id, string Key)> ArrangeLockedAsync(string type)
    {
        var item = await ArrangeStoryAsync(type);
        await ArrangeRunAsync(item.Id, null);
        return item;
    }

    private async Task ArrangeRunAsync(Guid item, Guid? session)
    {
        await using var database = await OpenDatabaseAsync();
        var run = new AutomationRunRows(item);
        if (session is not null)
        {
            run.WithStatus("running").WithPhase("working").WithSession(session);
        }

        await run.InsertAsync(database);
    }

    private async Task<Guid> ArrangeSessionAsync(Guid item)
    {
        await using var database = await OpenDatabaseAsync();
        var connection = await AgentSessionSeeds.InsertConnectionAsync(database);
        return await new AgentSessionSeeds(item, connection).WithState("working").InsertAsync(database);
    }

    private Task<string> SessionTokenAsync(Guid session) => Host.Services.GetRequiredService<IAgentSessionTokens>().IssueAsync(session);

    // Everything a refused call could have written.
    private async Task<Stored> StoredAsync(Guid item)
    {
        await using NpgsqlConnection database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<Stored>(
            """
            SELECT s.name AS State, w.story_points AS Points, w.status_line AS Status, w.revision AS Revision, w.assigned_to AS Assignee,
                   (SELECT count(*)::int FROM comment c WHERE c.work_item_id = w.id) AS Comments,
                   (SELECT count(*)::int FROM work_item_link l WHERE l.source_id = w.id) AS Links
            FROM work_item w JOIN state s ON s.id = w.state_id
            WHERE w.id = @item
            """,
            new { item });
    }

    private sealed record Stored(string State, decimal? Points, string? Status, int Revision, Guid? Assignee, int Comments, int Links);
}

using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Sprints;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.Instance.AgentConnections;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Retros.Analysis;

// A big delay from the sprint's close to the demo's data, through the real delay rule, questions and demo gate. Sam closes the
// sprint and Joel analyses it.
[TestFixture]
public class RetroAnalysisDelayJourneyTests : McpFixture
{
    private const string Cause = "Nobody was asked to merge.";
    private const string Change = "Ask for the merge when the pull request opens.";
    private const string Answer = "The test environment was down.";
    private const string PullRequest = "https://github.com/example/shop/pull/7";
    private static readonly Guid Ship = SeedIds.Projects.Ship;
    private static readonly DateTimeOffset T0 = new(2026, 10, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly RecordedAutomaticRuns _runs = new();

    protected override bool WithProbeTools => false;

    // Only notes when the run that follows the close has finished, so the test can wait for it.
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<ISprintDemos>();
        services.AddScoped<ISprintDemos>(provider => new RecordingSprintDemos(
            ActivatorUtilities.CreateInstance<ShipLean.Application.Features.Demos.SprintDemos>(provider), _runs));
    };

    [Test]
    [CancelAfter(120_000)]
    public async Task Delay_WhenTheSprintCloses_ShouldReachTheDemoWithItsCauseOrTheClosersAnswer()
    {
        await using var database = await OpenDatabaseAsync();
        await ConnectAgentAsync(database);
        var (sprintId, sprintName) = await SprintAsync(database);
        var (feature, task) = await SlowFeatureAsync(database, sprintId);

        using (var closed = await Api.ActingAs(TestUser.Sam).PostJsonAsync($"api/sprints/{sprintId}/rollover", new RolloverRequest([])))
        {
            closed.StatusCode.ShouldBe(HttpStatusCode.OK, await closed.Content.ReadAsStringAsync());
        }
        await _runs.WaitAsync(sprintId);

        var state = await Api.ActingAs(TestUser.Sam).GetJsonAsync<JsonElement>($"api/sprints/{sprintId}/demo");
        state.GetProperty("statusMessage").GetString().ShouldBe(SprintDemoGate.WaitingMessage);
        (await SessionModesAsync(database)).ShouldBeEmpty();

        var token = await TokenAsync(TestUser.Joel, ReadWritePlan);
        var exported = await ToolAsync(token, "export_retro_points", new { project = "SHIP", sprint = sprintName });
        var found = exported.GetProperty("delays").EnumerateArray().ToDictionary(delay => delay.GetProperty("kind").GetString()!);
        found.Keys.ShouldBe(["waitingForMerge", "blocked"], ignoreOrder: true);
        foreach (var delay in found.Values)
        {
            delay.GetProperty("feature").GetString().ShouldBe(feature);
            delay.GetProperty("hours").GetDouble().ShouldBe(6);
        }
        var merge = found["waitingForMerge"].GetProperty("waits").EnumerateArray().ShouldHaveSingleItem();
        merge.GetProperty("pull_request").GetString().ShouldBe(PullRequest);
        var blocked = found["blocked"].GetProperty("waits").EnumerateArray().ShouldHaveSingleItem();
        blocked.GetProperty("items").EnumerateArray().Select(item => item.GetString()).ShouldBe([task]);

        object[] said =
        [
            new { feature, kind = "waitingForMerge", cause_ref = "no-merge-ask", cause = Cause, evidence = "The pull request had no reviewer.", proposed_change = Change },
            new { feature, kind = "blocked" },
        ];
        var arguments = new Dictionary<string, object?>
        {
            ["project"] = "SHIP", ["sprint"] = sprintName, ["embedding_model"] = "e5-test", ["report_markdown"] = "# Report",
            ["points"] = Array.Empty<object>(), ["delays"] = said,
        };
        var preview = await ToolAsync(token, "record_retro_analysis", arguments);
        arguments["plan"] = preview.GetProperty("plan").GetString();
        var applied = await ToolAsync(token, "record_retro_analysis", arguments);

        var counts = applied.GetProperty("delays");
        (counts.GetProperty("explained").GetInt32(), counts.GetProperty("unexplained").GetInt32()).ShouldBe((1, 1));
        var (itemId, assignee) = await database.QuerySingleAsync<(Guid, Guid?)>(
            "SELECT id, assigned_to FROM work_item WHERE project_id = @Ship AND key = @key",
            new { Ship, key = applied.GetProperty("questions_item").GetString() });
        assignee.ShouldBe(SeedIds.Users.Sam);
        var question = (await database.QueryAsync<(int Number, string Text)>(
            "SELECT number, text FROM question WHERE work_item_id = @itemId", new { itemId })).ShouldHaveSingleItem();
        question.Text.ShouldStartWith($"{feature}, blocked: ");
        (await SessionModesAsync(database)).ShouldBe(["demo"]);

        var unanswered = await DemoDataAsync(sprintId);
        ShouldHaveBothDelays(unanswered, blockedCause: null);
        var delivered = await database.ExecuteScalarAsync<string>(
            "SELECT d.body::text FROM agent_delivery d JOIN agent_session s ON s.id = d.session_id WHERE s.mode = 'demo' ORDER BY d.created_at LIMIT 1");
        delivered.ShouldNotBeNull().ShouldContain(Cause);

        using (var answered = await Api.ActingAs(TestUser.Sam).PostJsonAsync(
            $"api/work-items/{itemId}/questions/{question.Number}/answer", new AnswerQuestionRequest(Answer)))
        {
            answered.StatusCode.ShouldBe(HttpStatusCode.NoContent, await answered.Content.ReadAsStringAsync());
        }

        // Still 1 explained: an answer is a cause, but nobody has proposed a change.
        ShouldHaveBothDelays(await DemoDataAsync(sprintId), blockedCause: Answer);
    }

    private static void ShouldHaveBothDelays(SprintDemoData data, string? blockedCause)
    {
        var delays = data.Features.ShouldHaveSingleItem().Delays.ToDictionary(delay => delay.Kind);
        delays.Keys.ShouldBe([FeatureDelayKind.WaitingForMerge, FeatureDelayKind.Blocked], ignoreOrder: true);
        var merge = delays[FeatureDelayKind.WaitingForMerge];
        (merge.Cause, merge.ProposedChange).ShouldBe((Cause, Change));
        var blocked = delays[FeatureDelayKind.Blocked];
        (blocked.Cause, blocked.ProposedChange).ShouldBe((blockedCause, null));
        (data.DelaySummary.Total, data.DelaySummary.Explained).ShouldBe((2, 1));
    }

    private async Task<SprintDemoData> DemoDataAsync(Guid sprintId)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISprintDemoData>().ReadAsync(sprintId, CancellationToken.None);
    }

    private async Task<JsonElement> ToolAsync(string token, string tool, object arguments)
    {
        var reply = await CallToolAsync(token, tool, JsonSerializer.Serialize(arguments));
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private static async Task<List<string>> SessionModesAsync(NpgsqlConnection database)
        => [.. await database.QueryAsync<string>(
            "SELECT s.mode FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE w.project_id = @Ship", new { Ship })];

    // A live connection, a repository and Automatic demos on.
    private async Task ConnectAgentAsync(NpgsqlConnection database)
    {
        var connectionId = (await AgentConnectionsWire.CreateAsync(Api.ActingAs(TestUser.Joel), "Relay")).Connection.Id;
        await database.ExecuteAsync(
            """
            UPDATE project SET agent_connection_id = @connectionId, repo_url = 'https://github.com/example/shop.git', repo_base_branch = 'main' WHERE id = @Ship;
            INSERT INTO project_demo_settings (project_id, automatic) VALUES (@Ship, true) ON CONFLICT (project_id) DO UPDATE SET automatic = true;
            """,
            new { Ship, connectionId });
    }

    // Ended long ago, with its close still to be decided.
    private static async Task<(Guid Id, string Name)> SprintAsync(NpgsqlConnection database)
    {
        var id = Guid.NewGuid();
        const string name = "Delay journey";
        await database.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date, rollover_status) VALUES (@id, @Ship, @name, DATE '2001-01-01', DATE '2001-01-14', 'pending')",
            new { id, Ship, name });
        return (id, name);
    }

    // Two tasks. The first is worked for 8 hours, Blocked for 6 of them. Its pull request merges 6 hours later, and only then does
    // the second start: 6 hours waiting for merge and 6 Blocked. The story is closed, so the rollover has nothing to move.
    private async Task<(string Feature, string FirstTask)> SlowFeatureAsync(NpgsqlConnection database, Guid sprintId)
    {
        var feature = await ItemAsync(database, new WorkItemBuilder(Ship).WithType("feature"));
        var story = await ItemAsync(database, new WorkItemBuilder(Ship).WithParent(feature.Id).WithSprint(sprintId).WithStateNamed("Closed"));
        var first = await ItemAsync(database, new WorkItemBuilder(Ship).WithType("task").WithParent(story.Id));
        var second = await ItemAsync(database, new WorkItemBuilder(Ship).WithType("task").WithParent(story.Id));

        await StateAsync(database, first.Id, 2, 0, SeedIds.States.Ship.TaskActive);
        await ChangeAsync(database, first.Id, 3, 1, """[{"field":"tags","from":[],"to":["blocked"]}]""");
        await ChangeAsync(database, first.Id, 4, 7, """[{"field":"tags","from":["blocked"],"to":[]}]""");
        await StateAsync(database, first.Id, 5, 8, SeedIds.States.Ship.TaskInReview);
        await StateAsync(database, second.Id, 2, 14, SeedIds.States.Ship.TaskActive);
        await StateAsync(database, second.Id, 3, 18, SeedIds.States.Ship.TaskInReview);

        foreach (var item in new[] { story.Id, first.Id })
        {
            await database.ExecuteAsync(
                "INSERT INTO work_item_link (id, source_id, link_type, url, title) VALUES (gen_random_uuid(), @item, 'url', @url, 'PR')",
                new { item, url = PullRequest });
        }
        await database.ExecuteAsync(
            "INSERT INTO link_state (url_key, url, state, as_of, source, merged_at) VALUES (link_url_key(@url), @url, 'merged', @at, 'github', @at)",
            new { url = PullRequest, at = T0.AddHours(14) });
        return (feature.Key, first.Key);
    }

    private static async Task<(Guid Id, string Key)> ItemAsync(NpgsqlConnection database, WorkItemBuilder builder)
    {
        var id = await builder.WithCreatedAt(T0).WithCreatedBy(SeedIds.Users.Joel).InsertAsync(database);
        // The builder stamps revision 1 with now(); pin it to the creation time so the history is deterministic.
        await database.ExecuteAsync("UPDATE revision SET changed_at = @at WHERE work_item_id = @id AND rev = 1", new { id, at = T0 });
        return (id, await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    private static Task StateAsync(NpgsqlConnection database, Guid id, int rev, int hours, Guid state)
        => ChangeAsync(database, id, rev, hours, $$"""[{"field":"state","from":null,"to":"{{state}}"}]""");

    private static Task ChangeAsync(NpgsqlConnection database, Guid id, int rev, int hours, string changes)
        => new RevisionBuilder(id).WithRev(rev).WithChangedAt(T0.AddHours(hours)).WithChangedBy(SeedIds.Users.Joel)
            .WithChanges(changes).InsertAsync(database);
}

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Application.Features.Webhooks;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.Webhooks;
using ShipLean.TestSupport.Usage;
using ShipLean.TestSupport.Webhooks;
using ShipLean.WebApi.Tests.Webhooks;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// The merged server parts together, each with the real other side: the move and its claim, the starter, the agent's report,
// the settler, the webhook, the sweeper and the panel's view. Only the restart test can switch the settler off.
[TestFixture]
public class AutomationEndToEndTests : WebhookApiTest
{
    private static int _pullRequests = 900;

    private bool _settlerIsDown;

    protected override IReadOnlyDictionary<string, string?> HostSettings => new Dictionary<string, string?> { [WebhookSecrets.GithubKey] = GithubSecret };

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IAutomationSettler>();
        services.AddSingleton<IAutomationSettler>(sp => new StoppableSettler(ActivatorUtilities.CreateInstance<AutomationSettler>(sp), () => _settlerIsDown));
    };

    private IAutomationStarter Starter => Host.Services.GetRequiredService<IAutomationStarter>();

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [SetUp]
    public async Task ResetAsync()
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE automation_run SET status = 'ended', ended_at = now(), end_reason = 'stayed' WHERE ended_at IS NULL");
        _settlerIsDown = false;
        Usage.Clear();
    }

    [Test]
    public async Task EndToEnd_WhenTheAgentMovesTheItem_ShouldShowFromAndToOnThePanelAndTrackOneFinishedEvent()
    {
        var work = await ArrangeAsync();
        var session = await MoveToActiveAsync(work);
        var working = await PanelSessionAsync(work, session);

        await RespondAsync(work, session, "Done.\n\n```shiplean-state\nResolved\n```");

        working.GetProperty("stateLocked").GetBoolean().ShouldBeTrue();
        var ended = await PanelSessionAsync(work, session);
        ended.GetProperty("stateLocked").GetBoolean().ShouldBeFalse();
        var result = ended.GetProperty("automationResult");
        (result.GetProperty("ok").GetBoolean(), result.GetProperty("text").GetString())
            .ShouldBe((true, "Next state: Resolved. Moved from Active to Resolved."));
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Resolved");
        Finished().ShouldBe(["moved"]);
    }

    [Test]
    public async Task EndToEnd_WhenAChainGoesOn_ShouldSendTheNextAgentThePreviousAnswer()
    {
        var work = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await AgentDispatchArrange.AddTransitionAsync(database, work.Arranged.Project.Id, WorkItemTypeId.Story, null, work.Arranged.Resolved, "Review it.");
        var first = await MoveToActiveAsync(work);

        await RespondAsync(work, first, "The cause is a stale cache.\n\n```shiplean-state\nResolved\n```");
        await Starter.StartForItemAsync(work.ItemId);

        var next = (await AgentDispatchArrange.DeliveriesAsync(database, work.ItemId))
            .Where(d => d.Action == "created" && d.SessionId != first).ShouldHaveSingleItem();
        var context = AgentDispatchArrange.BodyOf(next)["promptContext"]!.GetValue<string>();
        context.ShouldContain("Review it.");
        context.ShouldContain("The cause is a stale cache.");
        // The block was the first agent's instruction to ShipLean, and is no part of what it said.
        context.ShouldNotContain("```shiplean-state\nResolved");
    }

    [Test]
    public async Task EndToEnd_WhenAPullRequestMergesDuringTheRun_ShouldCloseTheItemWhenTheAgentIsDone()
    {
        var work = await ArrangeAsync();
        var pullRequest = Interlocked.Increment(ref _pullRequests);
        await LinkAsync(work.ItemId, WebhookDelivery.GithubUrl(pullRequest));
        await DeliverAsync(WebhookDelivery.Github(GithubSecret, "opened", pullRequest, "Add the thing", Next()));
        var session = await MoveToActiveAsync(work);

        var merged = await DeliverAsync(WebhookDelivery.Github(GithubSecret, "closed", pullRequest, "Add the thing", Next(), state: "closed", merged: true));
        var during = (await GetAsync(work.ItemId)).State.Name;
        await RespondAsync(work, session, "Done.\n\n```shiplean-state\nResolved\n```");

        merged.Closed.ShouldBeEmpty();
        during.ShouldBe("Active");
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
        var result = (await PanelSessionAsync(work, session)).GetProperty("automationResult").GetProperty("text").GetString();
        result.ShouldBe($"Moved to Closed, because GitHub {WebhookDelivery.GithubRepository}#{pullRequest} was merged.");
        Finished().ShouldBe(["closed"]);
    }

    [Test]
    public async Task EndToEnd_WhenSettlingIsLostInARestart_ShouldFinishFromTheSweeper()
    {
        var work = await ArrangeAsync();
        var session = await MoveToActiveAsync(work);
        _settlerIsDown = true;
        await RespondAsync(work, session, "Done.\n\n```shiplean-state\nResolved\n```");
        var before = await GetAsync(work.ItemId);
        using var refused = await Api.PatchJsonAsync($"api/work-items/{work.ItemId}", new JsonObject
        {
            ["expectedRevision"] = before.Revision,
            ["changes"] = new JsonObject { ["state"] = new JsonObject { ["value"] = work.Arranged.Resolved } },
        });
        await using var database = await OpenDatabaseAsync();
        // The minute the sweeper gives a settle before it takes it over.
        await database.ExecuteAsync("UPDATE automation_run SET settling_at = settling_at - interval '90 seconds' WHERE work_item_id = @ItemId", new { work.ItemId });
        _settlerIsDown = false;

        await ActivatorUtilities.CreateInstance<AutomationSweeper>(Host.Services).SweepAsync(CancellationToken.None);

        (before.State.Name, refused.StatusCode).ShouldBe(("Active", HttpStatusCode.Conflict));
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Resolved");
        var run = await database.QuerySingleAsync<(string, string?)>("SELECT status, end_reason FROM automation_run WHERE work_item_id = @ItemId", new { work.ItemId });
        run.ShouldBe(("ended", "moved"));
        Finished().ShouldBe(["moved"]);
    }

    // A project of its own with an automation from any state into Active, and a story in New.
    private async Task<Work> ArrangeAsync()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var item = await arranged.CreateItemAsync(Api);
        return new Work(arranged, item.Id);
    }

    private async Task<Guid> MoveToActiveAsync(Work work)
    {
        var revision = (await GetAsync(work.ItemId)).Revision;
        await AgentDispatchArrange.MoveAsync(Api, work.ItemId, revision, work.Arranged.Active);
        await Starter.StartForItemAsync(work.ItemId);
        await using var database = await OpenDatabaseAsync();
        return (await AgentDispatchArrange.SessionsAsync(database, work.ItemId)).ShouldHaveSingleItem().Id;
    }

    private async Task RespondAsync(Work work, Guid session, string body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(work.Arranged.ConnectionId!.Value, "Relay"), new AgentActivityCreate(session, "response", body, null, null, null, false, null, null));
    }

    private async Task<JsonElement> PanelSessionAsync(Work work, Guid session)
    {
        using var response = await Api.GetAsync($"api/work-items/{work.ItemId}/agent-sessions");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement.GetProperty("sessions").EnumerateArray()
            .Single(s => s.GetProperty("id").GetGuid() == session).Clone();
    }

    private IReadOnlyList<object> Finished()
        => [.. Usage.Events.Where(e => e.Name == UsageEventNames.AutomationFinished).Select(e => e.Properties[UsageProps.AutomationOutcome])];

    private sealed record Work(AgentDispatchArrange Arranged, Guid ItemId);

    // A settler that does nothing while the host is as good as down, as when a restart loses the call.
    private sealed class StoppableSettler(IAutomationSettler settler, Func<bool> isDown) : IAutomationSettler
    {
        public Task SettleForSessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
            => isDown() ? Task.CompletedTask : settler.SettleForSessionAsync(sessionId, cancellationToken);

        public Task SettleAsync(Guid runId, CancellationToken cancellationToken = default)
            => isDown() ? Task.CompletedTask : settler.SettleAsync(runId, cancellationToken);
    }
}

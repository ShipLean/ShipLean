using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// Starting a claimed run. The host's subscriber is removed, so the test is the one that starts it.
[TestFixture]
public class AutomationStartTests : ApiFixture
{
    private readonly SwitchableLimits _limits = new();

    private IAutomationStarter Starter => Host.Services.GetRequiredService<IAutomationStarter>();

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AgentDispatchSubscriber)));
        services.RemoveAll<IAgentStartLimits>();
        services.AddSingleton<IAgentStartLimits>(_limits);
    };

    [SetUp]
    public void Reset()
    {
        _limits.Block = null;
        _limits.Meanwhile = null;
        Usage.Clear();
    }

    private async Task<(AgentDispatchArrange Arranged, Guid ItemId, int Revision)> ClaimAsync(
        NpgsqlConnection database, bool connection = true, bool repository = true, string prompt = "Plan it.")
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api, connection, repository);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active, prompt);
        var item = await arranged.CreateItemAsync(Api);
        var moved = await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        return (arranged, item.Id, moved.Revision);
    }

    [TestCase(false, true, null, "noConnection")]
    [TestCase(true, false, null, "noRepository")]
    [TestCase(true, true, AgentStartBlock.AtCapacity, "atCapacity")]
    public async Task Start_WhenTheProjectHasNoConnection_ShouldReleaseAtOnceWithTheReason(
        bool connection, bool repository, AgentStartBlock? limit, string block)
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, itemId, revision) = await ClaimAsync(database, connection, repository);
        _limits.Block = limit;
        var released = new TaskCompletionSource<StateLockChanged>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(arranged.Project.Id, projectEvent =>
        {
            // The move's claim says locked; the event waited for here is the release.
            if (projectEvent is StateLockChanged { Locked: false } changed)
            {
                released.TrySetResult(changed);
            }

            return Task.CompletedTask;
        });

        await Starter.StartForItemAsync(itemId);
        await Starter.StartForItemAsync(itemId);

        var run = await database.QuerySingleAsync<(string Status, string EndReason, string Block)>(
            "SELECT status, end_reason, block FROM automation_run WHERE work_item_id = @itemId", new { itemId });
        run.ShouldBe(("ended", "notStarted", block));
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
        var finished = Usage.Events.Where(e => e.Name == UsageEventNames.AutomationFinished).ShouldHaveSingleItem();
        (finished.ProjectId, finished.Properties[UsageProps.AutomationOutcome], finished.Properties[UsageProps.ChainDepth])
            .ShouldBe((arranged.Project.Id, "notStarted", 1));
        using var response = await Api.PatchJsonAsync(
            $"api/work-items/{itemId}", new { expectedRevision = revision, changes = new { state = new { value = arranged.Resolved } } });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using var cancelled = timeout.Token.Register(() => released.TrySetCanceled());
        (await released.Task).WorkItemId.ShouldBe(itemId);
    }

    [Test]
    public async Task Start_WhenCalledTwiceAtOnce_ShouldOpenOneSession()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, itemId, _) = await ClaimAsync(database);
        var runId = await database.ExecuteScalarAsync<Guid>("SELECT id FROM automation_run WHERE work_item_id = @itemId", new { itemId });
        var barrier = new TaskCompletionSource();
        var racers = Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
        {
            await barrier.Task;
            await Starter.StartAsync(runId);
        })).ToList();

        barrier.SetResult();
        await Task.WhenAll(racers);

        var session = (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem();
        (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem();
        var run = await database.QuerySingleAsync<(string Status, Guid SessionId)>(
            "SELECT status, session_id FROM automation_run WHERE id = @runId", new { runId });
        run.ShouldBe(("running", session.Id));
        await using var scope = Host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IStateLockReads>().HeldAsync([itemId])).Keys.ShouldBe([itemId]);
        Usage.Events.Count(e => e.Name == UsageEventNames.AgentSessionOpened).ShouldBe(1);
        Usage.Events.ShouldNotContain(e => e.Name == UsageEventNames.AutomationFinished);
    }

    [Test]
    public async Task Start_WhenTheAgentStarts_ShouldSendThePromptAndTheClosingTextParagraph()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, itemId, _) = await ClaimAsync(database);
        await database.ExecuteAsync(
            "UPDATE state SET category = 'removed' WHERE id = @id", new { id = arranged.Resolved });

        await Starter.StartForItemAsync(itemId);

        var guidance = await GuidanceAsync(database, itemId);
        var names = (await database.QueryAsync<string>(
            "SELECT name FROM state WHERE project_id = @id AND type = 'story' AND category <> 'removed' AND archived_at IS NULL ORDER BY sort_order, name",
            new { id = arranged.Project.Id })).ToList();
        names.ShouldContain("Active");
        names.ShouldNotContain("Resolved");
        guidance.ShouldStartWith($"Plan it.\n\n{ClosingState.Guidance("User Story", names)}");
        var prompt = AgentDispatchArrange.BodyOf((await AgentDispatchArrange.DeliveriesAsync(database, itemId))[0])["promptContext"]!.GetValue<string>();
        prompt.ShouldContain("<state from=\"Any\" to=\"Active\"/>");
    }

    [Test]
    public async Task Start_WhenTheClaimIsFiveMinutesOld_ShouldStartNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, itemId, _) = await ClaimAsync(database);
        await database.ExecuteAsync(
            "UPDATE automation_run SET claimed_at = claimed_at - interval '6 minutes' WHERE work_item_id = @itemId", new { itemId });

        await Starter.StartForItemAsync(itemId);

        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Start_WhenTheClaimIsGivenUpWhileStarting_ShouldOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, itemId, _) = await ClaimAsync(database);
        _limits.Meanwhile = () => database.ExecuteAsync(
            "UPDATE automation_run SET status = 'ended', ended_at = now(), end_reason = 'notStarted' WHERE work_item_id = @itemId", new { itemId });

        await Starter.StartForItemAsync(itemId);

        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
        (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldBeEmpty();
        Usage.Events.ShouldNotContain(e => e.Name == UsageEventNames.AgentSessionOpened);
    }

    [Test]
    public async Task Start_WhenAnotherStartWonBeforeTheBlock_ShouldLeaveTheRunRunning()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, itemId, _) = await ClaimAsync(database);
        _limits.Block = AgentStartBlock.AtCapacity;
        _limits.Meanwhile = () => database.ExecuteAsync("UPDATE automation_run SET status = 'running' WHERE work_item_id = @itemId", new { itemId });

        await Starter.StartForItemAsync(itemId);

        (await database.ExecuteScalarAsync<string>("SELECT status FROM automation_run WHERE work_item_id = @itemId", new { itemId }))
            .ShouldBe("running");
        Usage.Events.ShouldNotContain(e => e.Name == UsageEventNames.AutomationFinished);
    }

    [Test]
    public async Task StartAgentByHand_WhenPressed_ShouldSendNoClosingTextParagraphAndNotLock()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);

        using var started = await Api.PostJsonAsync($"api/work-items/{item.Id}/agent-session");
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());

        (await GuidanceAsync(database, item.Id)).ShouldNotContain("shiplean-state");
        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Active);
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM automation_run WHERE work_item_id = @Id", new { item.Id })).ShouldBe(0);
    }

    private static async Task<string> GuidanceAsync(NpgsqlConnection database, Guid itemId)
    {
        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem();
        return AgentDispatchArrange.BodyOf(delivery)["guidance"]!.AsArray().Single()!["body"]!.GetValue<string>();
    }

    private sealed class SwitchableLimits : IAgentStartLimits
    {
        public AgentStartBlock? Block { get; set; }

        // What happens to the run between the starter reading it and writing: the check runs in that gap.
        public Func<Task>? Meanwhile { get; set; }

        public async Task<AgentStartBlock?> CheckAsync(Guid projectId, AgentConnection connection, CancellationToken cancellationToken)
        {
            if (Meanwhile is { } meanwhile)
            {
                await meanwhile();
            }

            return Block;
        }
    }
}

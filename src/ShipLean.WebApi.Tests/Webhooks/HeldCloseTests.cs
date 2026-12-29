using System.Collections.Concurrent;
using System.Reflection;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Application.Features.Webhooks;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.Webhooks;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.TestSupport.Webhooks;
using ShipLean.WebApi.Tests.AgentDispatch;
using ShipLean.WebApi.Tests.AgentDispatch.Automations;
using ShipLean.WebApi.Tests.Mcp.Work;

namespace ShipLean.WebApi.Tests.Webhooks;

// A merge that arrives while an automation's agent holds an item, through the real lock, starter, settler and sweeper. The host's
// subscriber is removed, so a test starts a claimed run when it wants to. Each test has a project of its own, with an automation
// on every move to Active, and pull request numbers of its own. The wrappers around the real parts only let a test act in a gap.
[TestFixture]
public class HeldCloseTests : WebhookApiTest
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static int _pullRequests = 500;

    private readonly Gaps _gaps = new();
    private readonly SwitchableLimits _limits = new();

    protected override IReadOnlyDictionary<string, string?> HostSettings => new Dictionary<string, string?> { [WebhookSecrets.GithubKey] = GithubSecret };

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AgentDispatchSubscriber)));
        services.RemoveAll<IAgentStartLimits>();
        services.AddSingleton<IAgentStartLimits>(_limits);
        services.RemoveAll<IAutomationSettler>();
        services.AddSingleton<IAutomationSettler>(sp => new WatchedSettler(ActivatorUtilities.CreateInstance<AutomationSettler>(sp), _gaps));
        services.RemoveAll<IHeldCloses>();
        services.AddSingleton<IHeldCloses>(sp => new WatchedHeldCloses(ActivatorUtilities.CreateInstance<HeldCloses>(sp), _gaps));
        WorkItemStoreDecoration.Decorate(services, (inner, _) =>
        {
            var proxy = DispatchProxy.Create<IWorkItemStore, AutomationSettlerTests.BeforePatchProxy>();
            var interfering = (AutomationSettlerTests.BeforePatchProxy)(object)proxy;
            interfering.Inner = inner;
            interfering.BeforePatch = id => _gaps.BeforePatch?.Invoke(id) ?? Task.CompletedTask;
            return proxy;
        });
    };

    private IAutomationStarter Starter => Host.Services.GetRequiredService<IAutomationStarter>();

    private IHeldCloses HeldCloses => Host.Services.GetRequiredService<IHeldCloses>();

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [SetUp]
    public async Task ResetAsync()
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE automation_run SET status = 'ended', ended_at = now(), end_reason = 'stayed' WHERE ended_at IS NULL");
        _gaps.Clear();
        _limits.Block = null;
        _limits.Meanwhile = null;
        Usage.Clear();
    }

    [Test]
    public async Task Merged_WhenTheItemIsLocked_ShouldKeepTheCloseAndLeaveTheItem()
    {
        var work = await ArrangeAsync();
        var session = await ClaimAndStartAsync(work);

        var delivered = await MergeAsync(work.PullRequest);
        var whileLocked = await GetAsync(work.ItemId);
        var kept = await RunAsync(work.ItemId);
        await RespondAsync(work, session, "Done.\n\n```shiplean-state\nNew\n```");

        delivered.Closed.ShouldBeEmpty();
        whileLocked.State.Name.ShouldBe("Active");
        UrlLink(whileLocked).Card.ShouldNotBeNull().State.ShouldBe(LinkCardState.Merged);
        (kept.Status, kept.Webhook).ShouldBe(("running", Reference(work.PullRequest)));
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
        (await ClosesAsync(work.ItemId)).ShouldBe(1);
        var ended = await RunAsync(work.ItemId);
        (ended.Status, ended.EndReason).ShouldBe(("ended", "closed"));
        Finished().ShouldBe(["closed"]);
    }

    [Test]
    public async Task Merged_WhenStopIsPressedAfterwards_ShouldCloseOnce()
    {
        var work = await ArrangeAsync();
        await ClaimAndStartAsync(work);
        await MergeAsync(work.PullRequest);

        await StopAsync(work);

        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
        (await ClosesAsync(work.ItemId)).ShouldBe(1);
        Finished().ShouldBe(["closed"]);
    }

    [TestCase("stopped")]
    [TestCase("givenUp")]
    public async Task Merged_WhenTheLockHasEnded_ShouldCloseAtOnce(string how)
    {
        var work = await ArrangeAsync();
        if (how == "stopped")
        {
            await ClaimAndStartAsync(work);
            await StopAsync(work);
        }
        else
        {
            // Never started and past its five minutes: the run is still open, and holds nothing.
            await ClaimAsync(work);
            await AgeClaimAsync(work.ItemId);
        }

        var delivered = await MergeAsync(work.PullRequest);

        delivered.Closed.ShouldBe([work.Key]);
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
        var run = await RunAsync(work.ItemId);
        (run.Status, run.Webhook).ShouldBe(("ended", null));
    }

    [Test]
    public async Task Merged_WhenTheLockBeginsDuringTheClose_ShouldKeepTheClose()
    {
        var work = await ArrangeAsync();
        var patches = 0;
        _gaps.BeforePatch = async id =>
        {
            patches++;
            await using var other = await OpenDatabaseAsync();
            await new AutomationRunRows(id).InsertAsync(other);
            throw ApiException.StateLocked("An agent has just taken the state.");
        };

        var delivered = await MergeAsync(work.PullRequest);

        delivered.Closed.ShouldBeEmpty();
        patches.ShouldBe(1);
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("New");
        (await RunAsync(work.ItemId)).Webhook.ShouldBe(Reference(work.PullRequest));
    }

    [Test]
    public async Task Merged_WhenOneOfTwoItemsIsLocked_ShouldCloseTheOther()
    {
        var work = await ArrangeAsync();
        var (other, otherKey, _) = await work.Arranged.CreateItemAsync(Api);
        await LinkAsync(other, WebhookDelivery.GithubUrl(work.PullRequest));
        await ClaimAsync(work);

        var delivered = await MergeAsync(work.PullRequest);

        delivered.Closed.ShouldBe([otherKey]);
        (await GetAsync(other)).State.Name.ShouldBe("Closed");
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Active");
    }

    [Test]
    public async Task Hold_WhenTwoPullRequestsMerge_ShouldKeepOneCloseNamedByTheLast()
    {
        var work = await ArrangeAsync();
        await ClaimAsync(work);

        var first = await HeldCloses.HoldAsync(work.ItemId, "GitHub acme/api#1");
        var second = await HeldCloses.HoldAsync(work.ItemId, "GitHub acme/api#2");

        (first, second).ShouldBe((true, true));
        (await RunAsync(work.ItemId)).Webhook.ShouldBe("GitHub acme/api#2");
    }

    // The hold has to wait for the run's row and look again: a give-up that has not committed still reads as a claim.
    [Test]
    public async Task Hold_WhenItWaitsBehindAGiveUp_ShouldBeFalse()
    {
        var work = await ArrangeAsync();
        await ClaimAsync(work);
        await using var database = await OpenDatabaseAsync();
        var runId = await database.ExecuteScalarAsync<Guid>("SELECT id FROM automation_run WHERE work_item_id = @ItemId", new { work.ItemId });
        await using var other = await OpenDatabaseAsync();
        await using var giveUp = await other.BeginTransactionAsync();
        (await AutomationRunWrites.EndClaimedAsync(giveUp, runId, null, TimeProvider.System.GetUtcNow())).ShouldBeTrue();

        var hold = HeldCloses.HoldAsync(work.ItemId, "GitHub acme/api#1");
        using var patience = new CancellationTokenSource(Patience);
        while (!await database.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE @blocker = ANY(pg_blocking_pids(pid)))",
            new { blocker = other.ProcessID }, cancellationToken: patience.Token)))
        {
            hold.IsCompleted.ShouldBeFalse("the hold did not wait for the give-up");
        }

        await giveUp.CommitAsync();

        (await hold).ShouldBeFalse();
        (await RunAsync(work.ItemId)).Webhook.ShouldBeNull();
    }

    [Test]
    public async Task Hold_WhenTheItemHasNoRun_ShouldBeFalse()
    {
        var work = await ArrangeAsync();

        (await HeldCloses.HoldAsync(work.ItemId, "GitHub acme/api#1")).ShouldBeFalse();
    }

    [Test]
    public async Task StillDue_WhenASecondPullRequestIsOpen_ShouldBeNull()
    {
        var work = await ArrangeAsync();
        await ClaimAsync(work);
        await MergeAsync(work.PullRequest);
        var before = await StillDueAsync(work.ItemId);

        await OpenSecondAsync(work);

        before.ShouldBe(work.Arranged.Project.State(WorkItemTypeId.Story, "Closed"));
        (await StillDueAsync(work.ItemId)).ShouldBeNull();
    }

    [Test]
    public async Task StillDue_WhenTheDoneStateWasReplaced_ShouldGiveTheNewOne()
    {
        var work = await ArrangeAsync();
        await ClaimAsync(work);
        await MergeAsync(work.PullRequest);
        var done = Guid.NewGuid();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            """
            UPDATE state SET archived_at = now() WHERE id = @closed;
            INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (@done, @projectId, 'story', 'Done', 'completed', 9);
            """,
            new { closed = work.Arranged.Project.State(WorkItemTypeId.Story, "Closed"), done, projectId = work.Arranged.Project.Id });

        (await StillDueAsync(work.ItemId)).ShouldBe(done);
    }

    // At capacity the merge lands between the starter reading the run and giving it up; with no connection, before it.
    [TestCase(true, AgentStartBlock.AtCapacity, "atCapacity")]
    [TestCase(false, null, "noConnection")]
    public async Task Start_WhenBlockedWhileACloseIsHeld_ShouldCloseTheItem(bool connection, AgentStartBlock? limit, string block)
    {
        var work = await ArrangeAsync(connection);
        await ClaimAsync(work);
        _limits.Block = limit;
        if (limit is null)
        {
            await MergeAsync(work.PullRequest);
        }
        else
        {
            _limits.Meanwhile = () => MergeAsync(work.PullRequest);
        }

        await Starter.StartForItemAsync(work.ItemId);

        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
        (await ClosesAsync(work.ItemId)).ShouldBe(1);
        var run = await RunAsync(work.ItemId);
        (run.Status, run.EndReason, run.Block).ShouldBe(("ended", "closed", block));
        Finished().ShouldBe(["closed"]);
    }

    [Test]
    public async Task Start_WhenBlockedAndTheHeldCloseIsNoLongerDue_ShouldEndNotStartedWithTheReason()
    {
        var work = await ArrangeAsync(connection: false);
        await ClaimAsync(work);
        await MergeAsync(work.PullRequest);
        await OpenSecondAsync(work);

        await Starter.StartForItemAsync(work.ItemId);

        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Active");
        var run = await RunAsync(work.ItemId);
        (run.Status, run.EndReason, run.Block).ShouldBe(("ended", "notStarted", "noConnection"));
        Finished().ShouldBe(["notStarted"]);
    }

    [Test]
    public async Task Sweep_WhenAGivenUpClaimHoldsAClose_ShouldCloseTheItem()
    {
        var work = await ArrangeAsync();
        await ClaimAsync(work);
        await MergeAsync(work.PullRequest);
        await AgeClaimAsync(work.ItemId);

        await SweepAsync();

        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
        (await ClosesAsync(work.ItemId)).ShouldBe(1);
        var run = await RunAsync(work.ItemId);
        (run.Status, run.EndReason).ShouldBe(("ended", "closed"));
        Finished().ShouldBe(["closed"]);
    }

    [Test]
    public async Task Sweep_WhenTwoSweepersGiveUpTheSameClaim_ShouldSayItAndCountItOnce()
    {
        var work = await ArrangeAsync();
        await ClaimAsync(work);
        await AgeClaimAsync(work.ItemId);
        // An older run that both passes settle first holds them until both have read the claim as theirs to give up.
        var ahead = await ArrangeAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            var session = await new AgentSessionSeeds(ahead.ItemId, ahead.Arranged.ConnectionId!.Value).WithState("completed").InsertAsync(database);
            await new AutomationRunRows(ahead.ItemId).WithStatus("running").WithSession(session)
                .WithClaimedAt(TimeProvider.System.GetUtcNow().AddHours(-1)).InsertAsync(database);
        }

        _gaps.BeforeSettle = Together(2);
        using var events = new AutomationReleaseTests.EventTap(Host.Services.GetRequiredService<IProjectEvents>());

        await Task.WhenAll(SweepAsync(), SweepAsync());

        (await RunAsync(work.ItemId)).EndReason.ShouldBe("notStarted");
        (await events.DrainAsync()).OfType<StateLockChanged>().Where(changed => changed.WorkItemId == work.ItemId).ShouldHaveSingleItem();
        Usage.Events.Count(e => e.Name == UsageEventNames.AutomationFinished && e.ProjectId == work.Arranged.Project.Id).ShouldBe(1);
    }

    [Test]
    public async Task Hold_WhenTheClaimIsGivenUpAtTheSameMoment_ShouldCloseOnce()
    {
        var closes = new List<int>();
        // Which of the two gets there first is left to chance, so it is run a few times; every order has to end the same way.
        foreach (var _ in Enumerable.Range(0, 8))
        {
            var work = await ArrangeAsync(connection: false);
            await ClaimAsync(work);

            await Task.WhenAll(MergeAsync(work.PullRequest), Starter.StartForItemAsync(work.ItemId));

            (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
            (await RunAsync(work.ItemId)).Status.ShouldBe("ended");
            closes.Add(await ClosesAsync(work.ItemId));
        }

        closes.ShouldAllBe(count => count == 1);
    }

    // The pull request that was closed unmerged, reopened and then merged carries the same name both times, so the run does not
    // change when the second merge is kept.
    [Test]
    public async Task Settle_WhenTheKeptPullRequestMergesWhileItIsAskedAbout_ShouldCloseTheItem()
    {
        var work = await ArrangeAsync();
        var second = Interlocked.Increment(ref _pullRequests);
        await LinkAsync(work.ItemId, WebhookDelivery.GithubUrl(second));
        var session = await ClaimAndStartAsync(work);
        await MergeAsync(work.PullRequest);
        await DeliverAsync(WebhookDelivery.Github(GithubSecret, "closed", second, "Second half", Next(), state: "closed"));
        await DeliverAsync(WebhookDelivery.Github(GithubSecret, "reopened", second, "Second half", Next()));
        var kept = (await RunAsync(work.ItemId)).Webhook;
        _gaps.AfterAsked = Once(() => MergeAsync(second));

        await RespondAsync(work, session, "Done.\n\n```shiplean-state\nResolved\n```");

        kept.ShouldBe(Reference(second));
        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Closed");
        (await RunAsync(work.ItemId)).EndReason.ShouldBe("closed");
    }

    [Test]
    public async Task Settle_WhenTheDoneStateIsReplacedBeforeTheWrite_ShouldCloseToTheNewOne()
    {
        var work = await ArrangeAsync();
        var session = await ClaimAndStartAsync(work);
        await MergeAsync(work.PullRequest);
        var done = Guid.NewGuid();
        var replace = Once(async () =>
        {
            await using var database = await OpenDatabaseAsync();
            await database.ExecuteAsync(
                """
                UPDATE state SET archived_at = now() WHERE id = @closed;
                INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (@done, @projectId, 'story', 'Done', 'completed', 9);
                """,
                new { closed = work.Arranged.Project.State(WorkItemTypeId.Story, "Closed"), done, projectId = work.Arranged.Project.Id });
        });
        _gaps.BeforePatch = _ => replace();

        await RespondAsync(work, session, "Done.");

        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Done");
        (await RunAsync(work.ItemId)).EndReason.ShouldBe("closed");
        Finished().ShouldBe(["closed"]);
    }

    [Test]
    public async Task Settle_WhenAPullRequestIsReopenedBeforeTheWrite_ShouldNotClose()
    {
        var work = await ArrangeAsync();
        var second = Interlocked.Increment(ref _pullRequests);
        await LinkAsync(work.ItemId, WebhookDelivery.GithubUrl(second));
        var session = await ClaimAndStartAsync(work);
        await DeliverAsync(WebhookDelivery.Github(GithubSecret, "closed", second, "Second half", Next(), state: "closed"));
        await MergeAsync(work.PullRequest);
        var reopen = Once(() => DeliverAsync(WebhookDelivery.Github(GithubSecret, "reopened", second, "Second half", Next())));
        _gaps.BeforePatch = _ => reopen();

        await RespondAsync(work, session, "Done.");

        (await GetAsync(work.ItemId)).State.Name.ShouldBe("Active");
        (await ClosesAsync(work.ItemId)).ShouldBe(0);
        (await RunAsync(work.ItemId)).EndReason.ShouldBe("stayed");
        Finished().ShouldBe(["stayed"]);
    }

    [Test]
    public async Task Merged_WhenTheLockBeginsOnTheLastTry_ShouldKeepTheClose()
    {
        var work = await ArrangeAsync();
        var patches = 0;
        _gaps.BeforePatch = async id =>
        {
            await using var other = await OpenDatabaseAsync();
            // Two saves by someone else make the first two tries stale; the lock begins under the third.
            if (++patches < 3)
            {
                await other.ExecuteAsync("UPDATE work_item SET revision = revision + 1 WHERE id = @id", new { id });
            }
            else
            {
                await new AutomationRunRows(id).InsertAsync(other);
            }
        };

        var delivered = await MergeAsync(work.PullRequest);

        delivered.Closed.ShouldBeEmpty();
        patches.ShouldBe(3);
        (await RunAsync(work.ItemId)).Webhook.ShouldBe(Reference(work.PullRequest));
        (await ClosesAsync(work.ItemId)).ShouldBe(0);
    }

    [Test]
    public async Task Session_WhenItWritesAfterItsRunEnded_ShouldNotSettleAgain()
    {
        var work = await ArrangeAsync();
        var session = await ClaimAndStartAsync(work);
        await StopAsync(work);
        var whenStopped = _gaps.SettledSessions.Count;

        await ReportAsync(work, session, "thought", "Still working.");

        whenStopped.ShouldBe(1);
        _gaps.SettledSessions.Count.ShouldBe(1);
    }

    private static Func<Task> Once(Func<Task> act)
    {
        var done = false;
        return () =>
        {
            if (done)
            {
                return Task.CompletedTask;
            }

            done = true;
            return act();
        };
    }

    // Holds every caller until as many as this have arrived; later calls go straight on.
    private static Func<Task> Together(int callers)
    {
        var arrived = 0;
        var all = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return async () =>
        {
            if (Interlocked.Increment(ref arrived) == callers)
            {
                all.SetResult();
            }

            using var patience = new CancellationTokenSource(Patience);
            await using var registration = patience.Token.Register(() => all.TrySetCanceled());
            await all.Task;
        };
    }

    // A story in New that links one pull request, in a project whose board starts an agent on every move to Active.
    private async Task<Work> ArrangeAsync(bool connection = true)
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api, connection);
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Id, WorkItemTypeId.Story, null, arranged.Active);
        var (itemId, key, _) = await arranged.CreateItemAsync(Api);
        var pullRequest = Interlocked.Increment(ref _pullRequests);
        await LinkAsync(itemId, WebhookDelivery.GithubUrl(pullRequest));
        return new Work(arranged, itemId, key, pullRequest);
    }

    private async Task ClaimAsync(Work work)
    {
        var item = await GetAsync(work.ItemId);
        await AgentDispatchArrange.MoveAsync(Api, work.ItemId, item.Revision, work.Arranged.Active);
    }

    private async Task<Guid> ClaimAndStartAsync(Work work)
    {
        await ClaimAsync(work);
        await Starter.StartForItemAsync(work.ItemId);
        await using var database = await OpenDatabaseAsync();
        return (await AgentDispatchArrange.SessionsAsync(database, work.ItemId)).ShouldHaveSingleItem().Id;
    }

    private async Task AgeClaimAsync(Guid itemId)
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE automation_run SET claimed_at = claimed_at - interval '6 minutes' WHERE work_item_id = @itemId", new { itemId });
    }

    private async Task StopAsync(Work work)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AgentPrompter>().StopAsync(work.ItemId, SeedIds.Users.Joel, CancellationToken.None);
    }

    private Task RespondAsync(Work work, Guid session, string body) => ReportAsync(work, session, "response", body);

    private async Task ReportAsync(Work work, Guid session, string type, string body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(work.Arranged.ConnectionId!.Value, "Relay"), new AgentActivityCreate(session, type, body, null, null, null, false, null, null));
    }

    private Task SweepAsync() => ActivatorUtilities.CreateInstance<AutomationSweeper>(Host.Services).SweepAsync(CancellationToken.None);

    private Task<WebhookResultDto> MergeAsync(int pullRequest)
        => DeliverAsync(WebhookDelivery.Github(GithubSecret, "closed", pullRequest, "Add the thing", Next(), state: "closed", merged: true));

    private async Task OpenSecondAsync(Work work)
    {
        var second = Interlocked.Increment(ref _pullRequests);
        await LinkAsync(work.ItemId, WebhookDelivery.GithubUrl(second));
        await DeliverAsync(WebhookDelivery.Github(GithubSecret, "opened", second, "Second half", Next()));
    }

    private static string Reference(int pullRequest) => $"GitHub {WebhookDelivery.GithubRepository}#{pullRequest}";

    private async Task<Guid?> StillDueAsync(Guid itemId)
    {
        await using var database = await OpenDatabaseAsync();
        await using var transaction = await database.BeginTransactionAsync();
        return await HeldCloses.StillDueAsync(itemId, transaction);
    }

    private async Task<(string Status, string? EndReason, string? Webhook, string? Block)> RunAsync(Guid itemId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(string, string?, string?, string?)>(
            "SELECT status, end_reason, pending_close_webhook, block FROM automation_run WHERE work_item_id = @itemId", new { itemId });
    }

    // How many times a webhook has moved the item's state.
    private async Task<int> ClosesAsync(Guid itemId)
        => (await HistoryAsync(itemId)).Revisions.Count(r => r.Origin == RevisionOrigin.Webhook && r.Changes.Any(c => c.Field == "state"));

    private IReadOnlyList<string> Finished()
        => [.. Usage.Events.Where(e => e.Name == UsageEventNames.AutomationFinished).Select(e => (string)e.Properties[UsageProps.AutomationOutcome])];

    private sealed record Work(AgentDispatchArrange Arranged, Guid ItemId, string Key, int PullRequest);

    // What a test does in a gap between two steps of the real parts.
    private sealed class Gaps
    {
        public Func<Guid, Task>? BeforePatch { get; set; }

        public Func<Task>? BeforeSettle { get; set; }

        public Func<Task>? AfterAsked { get; set; }

        private readonly ConcurrentQueue<Guid> _settled = new();

        public IReadOnlyCollection<Guid> SettledSessions => _settled;

        public void Settled(Guid sessionId) => _settled.Enqueue(sessionId);

        public void Clear()
        {
            BeforePatch = null;
            BeforeSettle = null;
            AfterAsked = null;
            _settled.Clear();
        }
    }

    private sealed class WatchedSettler(IAutomationSettler real, Gaps gaps) : IAutomationSettler
    {
        public Task SettleForSessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
        {
            gaps.Settled(sessionId);
            return real.SettleForSessionAsync(sessionId, cancellationToken);
        }

        public async Task SettleAsync(Guid runId, CancellationToken cancellationToken = default)
        {
            if (gaps.BeforeSettle is { } act)
            {
                await act();
            }

            await real.SettleAsync(runId, cancellationToken);
        }
    }

    private sealed class WatchedHeldCloses(IHeldCloses real, Gaps gaps) : IHeldCloses
    {
        public Task<bool> HoldAsync(Guid workItemId, string webhook, CancellationToken cancellationToken = default)
            => real.HoldAsync(workItemId, webhook, cancellationToken);

        public async Task<Guid?> StillDueAsync(Guid workItemId, System.Data.Common.DbTransaction transaction, CancellationToken cancellationToken = default)
        {
            var due = await real.StillDueAsync(workItemId, transaction, cancellationToken);
            if (gaps.AfterAsked is { } act)
            {
                await act();
            }

            return due;
        }
    }

    private sealed class SwitchableLimits : IAgentStartLimits
    {
        public AgentStartBlock? Block { get; set; }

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

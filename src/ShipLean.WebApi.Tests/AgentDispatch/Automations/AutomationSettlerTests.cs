using System.Data.Common;
using System.Reflection;
using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Work;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// The settler on runs arranged by hand. The lock and the kept close are doubles, so this is the settler alone; the store is the
// real one, wrapped so a test can act between what the settler decided and what it writes. Each run is on a story in New that
// Priya moved, while the signed-in user is Joel.
public class AutomationSettlerTests : ApiFixture
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly ActingStateLocks _locks = new();
    private readonly HeldClosesDouble _closes = new();
    private Func<Guid, Task>? _beforePatch;
    private Guid _claude;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IStateLocks>();
        services.AddSingleton<IStateLocks>(_locks);
        services.RemoveAll<IHeldCloses>();
        services.AddSingleton<IHeldCloses>(_closes);
        WorkItemStoreDecoration.Decorate(services, (inner, _) =>
        {
            var proxy = DispatchProxy.Create<IWorkItemStore, BeforePatchProxy>();
            var interfering = (BeforePatchProxy)(object)proxy;
            interfering.Inner = inner;
            interfering.BeforePatch = id => _beforePatch?.Invoke(id) ?? Task.CompletedTask;
            return proxy;
        });
    };

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private IAutomationSettler Settler => Host.Services.GetRequiredService<IAutomationSettler>();

    [OneTimeSetUp]
    public async Task ArrangeConnectionAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _claude = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await connection.ExecuteAsync("UPDATE agent_connection SET name = 'Claude' WHERE id = @_claude", new { _claude });
    }

    [SetUp]
    public void Reset()
    {
        _locks.EndsRuns = true;
        _closes.Clear();
        _closes.OnAsked = null;
        _beforePatch = null;
        Usage.Clear();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Settle_WhenTheAgentNamesAState_ShouldMoveTheItemAsTheAgentForTheStarter(bool lockEndsTheRun)
    {
        _locks.EndsRuns = lockEndsTheRun;
        var (item, run, _) = await ArrangeAsync(named: " active ");

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryActive);
        (await RevisionAsync(item)).ShouldBe((SeedIds.Users.Priya, "Claude"));
        (await RunAsync(run)).ShouldBe(("ended", "moved", (Guid?)SeedIds.States.Ship.StoryActive));
        Tracked().ShouldBe([("moved", 1, UsageOutcome.Ok)]);
    }

    [Test]
    public async Task Settle_WhenTheAgentNamesAState_ShouldAssignNobody()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active");

        await Settler.SettleAsync(run);

        var after = await ItemAsync(item);
        (after.StateId, after.AssigneeId).ShouldBe((SeedIds.States.Ship.StoryActive, null));
    }

    [Test]
    public async Task Settle_WhenNoBlock_ShouldLeaveTheItemAndEndStayed()
    {
        var (item, run, _) = await ArrangeAsync();

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", "stayed", null));
        Tracked().ShouldBe([("stayed", 1, UsageOutcome.Ok)]);
    }

    [TestCase("Removed", "unknownState")]
    [TestCase("Reviewed", "unknownState")]
    [TestCase("New", "sameState")]
    public async Task Settle_WhenTheStateIsUnknownOrRemovedCategory_ShouldLeaveTheItemAndKeepTheText(string named, string reason)
    {
        var (item, run, _) = await ArrangeAsync(named: named);

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", reason, null));
        (await TextAsync(run)).ShouldBe(named);
    }

    [Test]
    public async Task Settle_WhenTheBlockCouldNotBeRead_ShouldEndBadBlock()
    {
        var (item, run, _) = await ArrangeAsync(closing: "unreadable");

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", "badBlock", null));
    }

    [TestCase("failed", "failed")]
    [TestCase("canceled", "stopped")]
    [TestCase("stale", "stale")]
    public async Task Settle_WhenTheSessionFailedOrWasStopped_ShouldNotMoveWhateverTheTextSays(string sessionState, string reason)
    {
        var (item, run, _) = await ArrangeAsync(named: "Active", sessionState: sessionState);

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", reason, null));
    }

    [Test]
    public async Task Settle_WhenTheRunHasExpired_ShouldNotMove()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active", claimedAt: TimeProvider.System.GetUtcNow().AddHours(-25));

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", "expired", null));
    }

    [Test]
    public async Task Settle_WhenTheAgentIsStillAtWork_ShouldLeaveTheRunOpen()
    {
        var (_, run, _) = await ArrangeAsync(sessionState: "working", status: "running", closing: null);
        _closes.OnAsked = _ => throw new InvalidOperationException("A live run asks for no close.");

        await Settler.SettleAsync(run);

        (await RunAsync(run)).ShouldBe(("running", null, null));
        Tracked().ShouldBeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Settle_WhenAMergeWasHeld_ShouldCloseTheItemAndIgnoreTheAgentsState(bool lockEndsTheRun)
    {
        _locks.EndsRuns = lockEndsTheRun;
        var (item, run, _) = await ArrangeAsync(named: "Active", sessionState: "failed", pendingClose: "GitHub acme/api#7");
        _closes.MakeDue(item, SeedIds.States.Ship.StoryClosed);

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryClosed);
        (await RevisionAsync(item)).ShouldBe(((Guid?)null, null));
        (await RunAsync(run)).ShouldBe(("ended", "closed", (Guid?)SeedIds.States.Ship.StoryClosed));
        Tracked().ShouldBe([("closed", 1, UsageOutcome.Ok)]);
    }

    [Test]
    public async Task Settle_WhenTheHeldCloseIsNoLongerDue_ShouldUseTheAgentsState()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active", pendingClose: "GitHub acme/api#7");

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryActive);
        (await RunAsync(run)).ShouldBe(("ended", "moved", (Guid?)SeedIds.States.Ship.StoryActive));
    }

    [TestCase("Active")]
    [TestCase(null)]
    public async Task Settle_WhenAMergeIsHeldWhileSettling_ShouldCloseTheItem(string? named)
    {
        var (item, run, _) = await ArrangeAsync(named: named, closing: named is null ? "none" : "named", pendingClose: named is null ? "GitHub acme/api#6" : null);
        Task MergeAsync()
        {
            _closes.MakeDue(item, SeedIds.States.Ship.StoryClosed);
            return ExecuteAsync("UPDATE automation_run SET pending_close_webhook = 'GitHub acme/api#7' WHERE id = @run", new { run });
        }
        // With a state to move to, the merge lands before the patch; with none, while the settler is asking about an earlier one.
        if (named is null)
        {
            _closes.OnAsked = Once(MergeAsync);
        }
        else
        {
            _beforePatch = Once(MergeAsync);
        }

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryClosed);
        (await RunAsync(run)).ShouldBe(("ended", "closed", (Guid?)SeedIds.States.Ship.StoryClosed));
        Tracked().ShouldBe([("closed", 1, UsageOutcome.Ok)]);
    }

    [TestCase("stale")]
    [TestCase("working")]
    public async Task Settle_WhenAStaleSessionAnswersWhileSettling_ShouldUseTheAnswer(string before)
    {
        // A close that turns out not to be due makes the settler ask, which is where the late answer lands.
        var (item, run, session) = await ArrangeAsync(
            sessionState: before, status: "running", closing: null, pendingClose: "GitHub acme/api#7",
            claimedAt: before == "stale" ? null : TimeProvider.System.GetUtcNow().AddHours(-25));
        _closes.OnAsked = Once(() => RespondAsync(session, "Done.\n\n```shiplean-state\nActive\n```"));

        await Settler.SettleAsync(run);

        // Past 24 hours the answer is kept and moves nothing.
        var expected = before == "stale" ? ("ended", "moved", (Guid?)SeedIds.States.Ship.StoryActive) : ("ended", "expired", null);
        (await RunAsync(run)).ShouldBe(expected);
        (await TextAsync(run)).ShouldBe("Active");
        (await ItemAsync(item)).StateId.ShouldBe(expected.Item3 ?? SeedIds.States.Ship.StoryNew);
    }

    [Test]
    public async Task Settle_WhenStopIsPressedWhileSettling_ShouldNotMove()
    {
        var (item, run, session) = await ArrangeAsync(named: "Active");
        _beforePatch = Once(() => ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE id = @session", new { session }));

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", "stopped", null));
        Tracked().ShouldBe([("stopped", 1, UsageOutcome.Cancelled)]);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Settle_WhenStopWasPressed_ShouldEndStoppedAndApplyAHeldClose(bool held)
    {
        var (item, run, session) = await ArrangeAsync(sessionState: "working", status: "running", closing: null, pendingClose: held ? "GitHub acme/api#7" : null);
        await ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE id = @session", new { session });
        if (held)
        {
            _closes.MakeDue(item, SeedIds.States.Ship.StoryClosed);
        }

        await Settler.SettleForSessionAsync(session);

        (await ItemAsync(item)).StateId.ShouldBe(held ? SeedIds.States.Ship.StoryClosed : SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", held ? "closed" : "stopped", held ? SeedIds.States.Ship.StoryClosed : null));
    }

    [Test]
    public async Task Settle_WhenAPersonMovedTheItemAfterTheLockEnded_ShouldLeaveTheirMove()
    {
        // Settling for longer than two minutes: a leftover, which the person's move ends.
        var (item, run, _) = await ArrangeAsync(named: "Active", claimedAt: TimeProvider.System.GetUtcNow().AddHours(-1));
        await PersonMovesAsync(item, SeedIds.States.Ship.StoryResolved);

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryResolved);
        (await RunAsync(run)).ShouldBe(("ended", "overtaken", null));
        Tracked().ShouldBeEmpty();
    }

    [Test]
    public async Task Settle_WhenAPersonMovesTheItemWhileSettling_ShouldLeaveTheirMove()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active", claimedAt: TimeProvider.System.GetUtcNow().AddHours(-1));
        _beforePatch = Once(() => PersonMovesAsync(item, SeedIds.States.Ship.StoryResolved));

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryResolved);
        (await RunAsync(run)).ShouldBe(("ended", "overtaken", null));
        Tracked().ShouldBeEmpty();
    }

    [Test]
    public async Task Settle_WhenCalledTwiceAtOnce_ShouldMoveOnceAndTrackOnce()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active");
        var before = (await ItemAsync(item)).Revision;
        // Both have decided to move before either writes.
        _beforePatch = Together(2);

        await Task.WhenAll(Settler.SettleAsync(run), Settler.SettleAsync(run));

        (await ItemAsync(item)).Revision.ShouldBe(before + 1);
        (await RunAsync(run)).ShouldBe(("ended", "moved", (Guid?)SeedIds.States.Ship.StoryActive));
        Tracked().ShouldBe([("moved", 1, UsageOutcome.Ok)]);
    }

    [Test]
    public async Task Settle_WhenCalledTwiceAtOnceWithNoMove_ShouldTrackOnce()
    {
        var (_, run, _) = await ArrangeAsync(pendingClose: "GitHub acme/api#7");
        var together = Together(2);
        _closes.OnAsked = together;

        await Task.WhenAll(Settler.SettleAsync(run), Settler.SettleAsync(run));

        Tracked().ShouldBe([("stayed", 1, UsageOutcome.Ok)]);
    }

    [Test]
    public async Task Settle_WhenTheRevisionChangedMeanwhile_ShouldRetry()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active");
        _beforePatch = Once(() => EditAsync(item));

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryActive);
        (await RunAsync(run)).ShouldBe(("ended", "moved", (Guid?)SeedIds.States.Ship.StoryActive));
    }

    [Test]
    public async Task Settle_WhenTheRevisionKeepsChanging_ShouldGiveUpAfterThreeRetriesAndLeaveTheRunOpen()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active");
        var patches = 0;
        _beforePatch = id =>
        {
            patches++;
            return EditAsync(id);
        };

        await Settler.SettleAsync(run);

        (patches, (await ItemAsync(item)).StateId).ShouldBe((4, SeedIds.States.Ship.StoryNew));
        (await RunAsync(run)).ShouldBe(("settling", null, null));
    }

    [Test]
    public async Task Settle_WhenTheMoveIsRefused_ShouldEndMoveRefused()
    {
        var (item, run, _) = await ArrangeAsync(named: "Active");
        _beforePatch = _ => throw ApiException.Validation("A rule says no.");

        await Settler.SettleAsync(run);

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryNew);
        (await RunAsync(run)).ShouldBe(("ended", "moveRefused", (Guid?)SeedIds.States.Ship.StoryActive));
        Tracked().ShouldBe([("moveRefused", 1, UsageOutcome.Error)]);
    }

    [Test]
    public async Task Settle_WhenTheWriteFails_ShouldLeaveTheRunOpenWithoutThrowing()
    {
        var (_, run, _) = await ArrangeAsync(named: "Active");
        _beforePatch = _ => throw new InvalidOperationException("The database went away.");

        await Should.NotThrowAsync(() => Settler.SettleAsync(run));

        (await RunAsync(run)).ShouldBe(("settling", null, null));
        Tracked().ShouldBeEmpty();
    }

    [Test]
    public async Task Settle_WhenThereIsNoRequest_ShouldWork()
    {
        var (item, run, session) = await ArrangeAsync(named: "Active", chainDepth: 2);
        Task background;
        using (ExecutionContext.SuppressFlow())
        {
            background = Task.Run(() => Settler.SettleForSessionAsync(session));
        }

        await background;

        (await ItemAsync(item)).StateId.ShouldBe(SeedIds.States.Ship.StoryActive);
        Tracked().ShouldBe([("moved", 2, UsageOutcome.Ok)]);
        (await RunAsync(run)).Item1.ShouldBe("ended");
    }

    // A settle reached from a request (a Stop, an answer) is nobody's tab's doing: every tab has to hear that the lock ended.
    [Test]
    public async Task Settle_WhenReachedFromATabsRequest_ShouldSayTheStateIsNoLongerLockedToEveryTab()
    {
        var (item, run, _) = await ArrangeAsync();
        var published = new TaskCompletionSource<StateLockChanged>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(SeedIds.Projects.Ship, projectEvent =>
        {
            if (projectEvent is StateLockChanged changed && changed.WorkItemId == item)
            {
                published.TrySetResult(changed);
            }

            return Task.CompletedTask;
        });
        var requests = Host.Services.GetRequiredService<IHttpContextAccessor>();
        var request = new DefaultHttpContext();
        request.Request.Headers["X-ShipLean-Client"] = "a-tab";
        requests.HttpContext = request;

        await Settler.SettleAsync(run);

        using var patience = new CancellationTokenSource(Patience);
        await using var registration = patience.Token.Register(() => published.TrySetCanceled());
        var ended = await published.Task;
        (ended.Locked, ended.ClientId).ShouldBe((false, null));
    }

    private static Func<Guid, Task> Once(Func<Task> act)
    {
        var done = false;
        return _ =>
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
    private static Func<Guid, Task> Together(int callers)
    {
        var arrived = 0;
        var all = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return async _ =>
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

    // A story in New with a run from Active to New and its session, settling after a completed answer unless told otherwise.
    private async Task<(Guid Item, Guid Run, Guid Session)> ArrangeAsync(
        string? named = null, string? closing = "none", string sessionState = "completed", string status = "settling", string? pendingClose = null,
        DateTimeOffset? claimedAt = null, int chainDepth = 1)
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).WithState(SeedIds.States.Ship.StoryNew).InsertAsync(connection);
        var session = await new AgentSessionSeeds(item, _claude).WithState(sessionState).WithCreatedBy(SeedIds.Users.Priya).InsertAsync(connection);
        var claimed = claimedAt ?? TimeProvider.System.GetUtcNow();
        var run = new AutomationRunRows(item).WithStates(SeedIds.States.Ship.StoryActive, SeedIds.States.Ship.StoryNew).WithSession(session)
            .WithStartedBy(SeedIds.Users.Priya).WithConnection(_claude).WithStatus(status).WithClaimedAt(claimed).WithChain(chainDepth);
        if (status == "settling")
        {
            run.WithSettlingAt(claimed);
        }

        if (named is not null)
        {
            run.WithClosing("named", named);
        }
        else if (closing is not null)
        {
            run.WithClosing(closing);
        }

        if (pendingClose is not null)
        {
            run.WithPendingClose(pendingClose);
        }

        return (item, await run.InsertAsync(connection), session);
    }

    private async Task ExecuteAsync(string sql, object parameters)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(sql, parameters);
    }

    private Task EditAsync(Guid item) => ExecuteAsync("UPDATE work_item SET revision = revision + 1 WHERE id = @item", new { item });

    // What a person's move leaves behind: the new state, a new revision and the leftover run ended.
    private Task PersonMovesAsync(Guid item, Guid state)
        => ExecuteAsync(
            """
            UPDATE work_item SET state_id = @state, revision = revision + 1 WHERE id = @item;
            UPDATE automation_run SET status = 'ended', ended_at = now(), end_reason = 'overtaken' WHERE work_item_id = @item AND ended_at IS NULL;
            """,
            new { item, state });

    private async Task RespondAsync(Guid session, string body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(_claude, "Claude"), new AgentActivityCreate(session, "response", body, null, null, null, false, null, null));
    }

    private async Task<(Guid StateId, Guid? AssigneeId, int Revision)> ItemAsync(Guid item)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<(Guid, Guid?, int)>("SELECT state_id, assigned_to, revision FROM work_item WHERE id = @item", new { item });
    }

    private async Task<(Guid? ChangedBy, string? Agent)> RevisionAsync(Guid item)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<(Guid?, string?)>(
            "SELECT changed_by, agent_name FROM revision WHERE work_item_id = @item ORDER BY rev DESC LIMIT 1", new { item });
    }

    private async Task<(string Status, string? Reason, Guid? NextStateId)> RunAsync(Guid run)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<(string, string?, Guid?)>("SELECT status, end_reason, next_state_id FROM automation_run WHERE id = @run", new { run });
    }

    private async Task<string?> TextAsync(Guid run)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<string?>("SELECT next_state_text FROM automation_run WHERE id = @run", new { run });
    }

    private IReadOnlyList<(string Outcome, int Depth, UsageOutcome Result)> Tracked()
        => [.. Usage.Events.Where(e => e.Name == UsageEventNames.AutomationFinished)
            .Select(e => ((string)e.Properties[UsageProps.AutomationOutcome], (int)e.Properties[UsageProps.ChainDepth], e.Outcome))];

    // Does to the run what the real lock does when the store changes a state: ends its own run as moved or closed, and a leftover
    // as overtaken. EndsRuns false leaves every run open, so only the settler's own hook ends it.
    private sealed class ActingStateLocks : IStateLocks
    {
        public bool EndsRuns { get; set; } = true;

        public async Task<IReadOnlyList<ProjectEvent>> MoveAsync(StateMove move, DbTransaction transaction, CancellationToken cancellationToken = default)
        {
            var open = await transaction.Connection!.QuerySingleOrDefaultAsync<Guid?>(
                "SELECT id FROM automation_run WHERE work_item_id = @WorkItemId AND ended_at IS NULL FOR UPDATE", new { move.WorkItemId }, transaction);
            if (open is not { } run || !EndsRuns)
            {
                return [];
            }

            var reason = move.Source == StateMoveSource.Webhook ? AutomationEndReason.Closed : AutomationEndReason.Moved;
            reason = run == move.RunId ? reason : AutomationEndReason.Overtaken;
            await AutomationRunWrites.EndAsync(transaction, run, reason, move.At, nextStateId: run == move.RunId ? move.ToStateId : null);
            return [];
        }
    }

    private sealed class HeldClosesDouble : IHeldCloses
    {
        private readonly Dictionary<Guid, Guid> _due = [];

        public Func<Guid, Task>? OnAsked { get; set; }

        public void MakeDue(Guid item, Guid state) => _due[item] = state;

        public void Clear() => _due.Clear();

        public Task<bool> HoldAsync(Guid workItemId, string webhook, CancellationToken cancellationToken = default) => Task.FromResult(false);

        // The answer is what was due when asked; OnAsked runs after it, as something that lands while the settler works on it.
        public async Task<Guid?> StillDueAsync(Guid workItemId, DbTransaction transaction, CancellationToken cancellationToken = default)
        {
            var due = _due.TryGetValue(workItemId, out var state) ? state : (Guid?)null;
            if (OnAsked is { } act)
            {
                await act(workItemId);
            }

            return due;
        }
    }

    public class BeforePatchProxy : DispatchProxy
    {
        public IWorkItemStore Inner { get; set; } = null!;

        public Func<Guid, Task> BeforePatch { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => targetMethod!.Name == nameof(IWorkItemStore.PatchAsync) ? PatchAsync(targetMethod, args!) : targetMethod.Invoke(Inner, args);

        private async Task<WriteOutcome> PatchAsync(MethodInfo method, object?[] args)
        {
            await BeforePatch((Guid)args[0]!);
            return await (Task<WriteOutcome>)method.Invoke(Inner, args)!;
        }
    }
}

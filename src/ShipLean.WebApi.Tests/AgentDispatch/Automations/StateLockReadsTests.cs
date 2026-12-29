using System.Collections.Concurrent;
using System.Diagnostics;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Automations;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// The reads over automation_run, on rows arranged by hand: a fixed clock and a given viewer zone, so every label is literal.
// Each run moved a story from New to Active.
public class StateLockReadsTests : ApiFixture
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 14, 10, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Claimed = new(2026, 12, 29, 14, 2, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LateEveningBefore = new(2026, 12, 28, 20, 0, 0, TimeSpan.Zero);

    private Guid _claude;
    private Guid _cursor;

    [OneTimeSetUp]
    public async Task ArrangeConnectionsAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _claude = await ConnectionAsync(connection, "Claude");
        _cursor = await ConnectionAsync(connection, "Cursor");
    }

    [Test]
    public async Task HeldAsync_WhenTheStateIsHeld_ShouldNameTheAgentAndSince()
    {
        await using var connection = await OpenDatabaseAsync();
        var (item, _) = await RunningAsync(connection);
        var key = await KeyAsync(connection, item);

        var held = await Reads().HeldAsync([item]);

        held[item].ShouldBe(new HeldState(item, key, "Claude",
            $"{key} stays in Active: Claude has been working on it since 14:02. Stop the agent on the item's page to move it yourself."));
    }

    [Test]
    public async Task HeldAsync_WhenTheRunIsALeftover_ShouldBeEmpty()
    {
        await using var connection = await OpenDatabaseAsync();
        var (item, _) = await RunningAsync(connection, sessionState: "completed");

        var held = await Reads().HeldAsync([item]);

        held.ShouldBeEmpty();
    }

    [Test]
    public async Task HeldAsync_WhenGivenATransaction_ShouldSeeItsRows()
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        await using var transaction = await connection.BeginTransactionAsync();
        await Run(item).WithClaimedAt(Now).InsertAsync(connection);

        var outside = await Reads().HeldAsync([item]);
        var inside = await Reads().HeldAsync([item], transaction);

        outside.ShouldBeEmpty();
        inside.Keys.ShouldBe([item]);
    }

    [Test]
    public async Task ForItemsAsync_WhenManyItems_ShouldRunOneQuery()
    {
        await using var connection = await OpenDatabaseAsync();
        var (first, firstSession) = await RunningAsync(connection);
        var (second, _) = await RunningAsync(connection);
        var (third, _) = await RunningAsync(connection);
        var reads = Reads();
        IReadOnlyDictionary<Guid, StateLockDto> locks = new Dictionary<Guid, StateLockDto>();
        IReadOnlyDictionary<Guid, StateLockDto> none = locks;

        var many = await CountQueriesAsync(async () => locks = await reads.ForItemsAsync([first, second, third]));
        var empty = await CountQueriesAsync(async () => none = await reads.ForItemsAsync([]));

        (many, empty, locks.Count, none.Count).ShouldBe((1, 0, 3, 0));
        locks[first].ShouldBe(new StateLockDto("Claude", "working", Claimed, "14:02", "New → Active", "today 14:02", firstSession));
    }

    [Test]
    public async Task ForItemsAsync_WhenTheConnectionIsUnknown_ShouldSayTheAgent()
    {
        await using var connection = await OpenDatabaseAsync();
        var unnamed = await ItemAsync(connection);
        await Run(unnamed).WithClaimedAt(Now).InsertAsync(connection);
        var named = await ItemAsync(connection);
        await Run(named).WithClaimedAt(Now).WithConnection(_cursor).InsertAsync(connection);

        var locks = await Reads().ForItemsAsync([unnamed, named]);

        (locks[unnamed].AgentName, locks[named].AgentName).ShouldBe(("The agent", "Cursor"));
    }

    [Test]
    public async Task ForItemsAsync_WhenTheViewerIsInAnotherZone_ShouldLabelInTheirZone()
    {
        await using var connection = await OpenDatabaseAsync();
        var (item, _) = await RunningAsync(connection, claimedAt: LateEveningBefore);

        var utc = (await Reads().ForItemsAsync([item]))[item];
        var bangkok = (await Reads(ViewerZoneTestData.Bangkok).ForItemsAsync([item]))[item];

        (utc.SinceLabel, utc.StartedLabel).ShouldBe(("Mon 28 Dec 20:00", "Mon 28 Dec 20:00"));
        (bangkok.SinceLabel, bangkok.StartedLabel).ShouldBe(("03:00", "today 03:00"));
    }

    [Test]
    public async Task ForSessionsAsync_WhenTheAgentNamedAnUnknownState_ShouldSayWhichAndNotBeOk()
    {
        var view = await ViewAsync(run => run.Ended("unknownState").WithClosing("named", "Reviewed"));

        view.ShouldBe(new AutomationSessionView(false,
            new AutomationResultDto(false, "The agent asked for “Reviewed”, which is not a state of this User Story. The item stayed in Active.")));
    }

    [Test]
    public async Task ForSessionsAsync_WhenTheRunFailed_ShouldHaveNoResult()
    {
        var view = await ViewAsync(run => run.Ended("failed").WithClosing("named", "Resolved"));

        view.ShouldBe(new AutomationSessionView(false, null));
    }

    [TestCase("stale")]
    [TestCase("expired")]
    public async Task ForSessionsAsync_WhenTheAnswerCameAfterTheLockEnded_ShouldSaySo(string reason)
    {
        var view = await ViewAsync(run => run.Ended(reason).WithClosing("named", "Resolved"));

        view.Result.ShouldBe(new AutomationResultDto(false, "The agent asked for “Resolved” after the lock had ended. The item was not moved."));
    }

    [TestCase("stale")]
    [TestCase("expired")]
    public async Task ForSessionsAsync_WhenTheLockEndedWithNoNamedState_ShouldHaveNoResult(string reason)
    {
        var view = await ViewAsync(run => run.Ended(reason).WithClosing("none"));

        view.ShouldBe(new AutomationSessionView(false, null));
    }

    [Test]
    public async Task ForSessionsAsync_WhenTheRunMovedAndTheChainStopped_ShouldNameBothStates()
    {
        var view = await ViewAsync(run => run.Ended("moved").WithClosing("named", "resolved", SeedIds.States.Ship.StoryResolved).WithChain(3, stopped: "limit"));

        view.Result.ShouldBe(new AutomationResultDto(false,
            "Next state: Resolved. Moved from Active to Resolved. No automation started: 3 had run in a row without a person."));
    }

    [Test]
    public async Task ForSessionsAsync_WhenAKeptCloseWasApplied_ShouldNameTheMerge()
    {
        var view = await ViewAsync(run => run.Ended("closed").WithClosing("none", null, SeedIds.States.Ship.StoryClosed).WithPendingClose("pull request #7"));

        view.Result.ShouldBe(new AutomationResultDto(true, "Moved to Closed, because pull request #7 was merged."));
    }

    [Test]
    public async Task ForSessionsAsync_WhenTheRunStillHolds_ShouldBeLockedAndLeaveOutLeftovers()
    {
        await using var connection = await OpenDatabaseAsync();
        var (_, held) = await RunningAsync(connection);
        var (_, leftover) = await RunningAsync(connection, sessionState: "completed");

        var views = await Reads().ForSessionsAsync([held, leftover]);

        views.ShouldHaveSingleItem().ShouldBe(new KeyValuePair<Guid, AutomationSessionView>(held, new AutomationSessionView(true, null)));
    }

    [Test]
    public async Task NoticeAsync_WhenTheLastMoveStartedNoAgent_ShouldSayWhy()
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        await Run(item).Ended("notStarted").WithBlock("noRepository").InsertAsync(connection);

        var notice = await Reads().NoticeAsync(item);

        notice.ShouldBe("The move to Active started no agent. This project has no repository. Add its URL in the project's General settings.");
    }

    [Test]
    public async Task NoticeAsync_WhenTheItemHasMovedOnSinceTheMoveThatStartedNoAgent_ShouldBeNull()
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        await Run(item).Ended("notStarted").WithBlock("noRepository").InsertAsync(connection);
        // A move that no automation matches writes no run, so only the item's state shows it.
        await connection.ExecuteAsync("UPDATE work_item SET state_id = @state WHERE id = @item", new { state = SeedIds.States.Ship.StoryResolved, item });

        var notice = await Reads().NoticeAsync(item);

        notice.ShouldBeNull();
    }

    [Test]
    public async Task NoticeAsync_WhenANewerSessionExists_ShouldBeNull()
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        await Run(item).Ended("notStarted").WithBlock("noRepository").InsertAsync(connection);
        await SessionAsync(connection, item, "completed", Claimed.AddMinutes(1));

        var notice = await Reads().NoticeAsync(item);

        notice.ShouldBeNull();
    }

    [Test]
    public async Task NoticeAsync_WhenAStopIsNotConfirmed_ShouldSaySo()
    {
        await using var connection = await OpenDatabaseAsync();
        var (item, session) = await RunningAsync(connection);
        await StopAsync(connection, session);

        var notice = await Reads().NoticeAsync(item);

        notice.ShouldBe("Claude has not confirmed the stop yet. Until it does, a move starts no automation.");
    }

    [Test]
    public async Task NoticeAsync_WhenAStopIsNotConfirmedAndTheLastMoveStartedNoAgent_ShouldSayTheStop()
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        var session = await SessionAsync(connection, item, "working", Claimed.AddMinutes(-1));
        await StopAsync(connection, session);
        await Run(item).Ended("notStarted").WithBlock("liveSession").InsertAsync(connection);

        var notice = await Reads().NoticeAsync(item);

        notice.ShouldBe("Claude has not confirmed the stop yet. Until it does, a move starts no automation.");
    }

    [Test]
    public async Task NoticeAsync_WhenADesignSessionIsAskedToStop_ShouldBeNull()
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        var session = await DesignSessionAsync(connection, item, Claimed);
        await StopAsync(connection, session);

        var notice = await Reads().NoticeAsync(item);

        notice.ShouldBeNull();
    }

    [Test]
    public async Task NoticeAsync_WhenADesignSessionOpenedAfterTheMove_ShouldStillSayWhy()
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        await Run(item).Ended("notStarted").WithBlock("atCapacity").InsertAsync(connection);
        await DesignSessionAsync(connection, item, Claimed.AddMinutes(1));

        var notice = await Reads().NoticeAsync(item);

        notice.ShouldBe("The move to Active started no agent. This agent connection is at its limit of running sessions for the project. Try again when one has finished.");
    }

    [Test]
    public async Task NoticeAsync_WhenTheAgentStartedAndIsNotStopping_ShouldBeNull()
    {
        await using var connection = await OpenDatabaseAsync();
        var (working, _) = await RunningAsync(connection);
        var ended = await ItemAsync(connection);
        await Run(ended).Ended("stayed").InsertAsync(connection);

        var notices = (await Reads().NoticeAsync(working), await Reads().NoticeAsync(ended));

        notices.ShouldBe((null, null));
    }

    private StateLockReads Reads(TimeZoneInfo? zone = null)
        => new(Host.Services.GetRequiredService<NpgsqlDataSource>(), new FakeTimeProvider(Now), new FixedViewerZone(zone));

    private static AutomationRunRows Run(Guid item)
        => new AutomationRunRows(item).WithStates(SeedIds.States.Ship.StoryNew, SeedIds.States.Ship.StoryActive).WithClaimedAt(Claimed);

    private static Task<Guid> ItemAsync(NpgsqlConnection connection)
        => new WorkItemBuilder(SeedIds.Projects.Ship).WithState(SeedIds.States.Ship.StoryActive).InsertAsync(connection);

    private Task<Guid> SessionAsync(NpgsqlConnection connection, Guid item, string state, DateTimeOffset createdAt)
        => new AgentSessionSeeds(item, _claude).WithState(state).WithCreatedAt(createdAt).InsertAsync(connection);

    private static Task StopAsync(NpgsqlConnection connection, Guid session)
        => connection.ExecuteAsync("UPDATE agent_session SET stop_requested_at = @Now WHERE id = @session", new { Now, session });

    private async Task<Guid> DesignSessionAsync(NpgsqlConnection connection, Guid item, DateTimeOffset createdAt)
    {
        var session = await SessionAsync(connection, item, "working", createdAt);
        await connection.ExecuteAsync("UPDATE agent_session SET mode = 'design', design_name = 'board' WHERE id = @session", new { session });
        return session;
    }

    private async Task<(Guid Item, Guid Session)> RunningAsync(NpgsqlConnection connection, string sessionState = "working", DateTimeOffset? claimedAt = null)
    {
        var item = await ItemAsync(connection);
        var session = await SessionAsync(connection, item, sessionState, claimedAt ?? Claimed);
        await Run(item).WithClaimedAt(claimedAt ?? Claimed).WithStatus("running").WithPhase("working").WithSession(session).InsertAsync(connection);
        return (item, session);
    }

    // What the session of one ended run reads as.
    private async Task<AutomationSessionView> ViewAsync(Func<AutomationRunRows, AutomationRunRows> ended)
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await ItemAsync(connection);
        var session = await SessionAsync(connection, item, "completed", Claimed);
        await ended(Run(item).WithSession(session)).InsertAsync(connection);

        return (await Reads().ForSessionsAsync([session]))[session];
    }

    private static Task<string> KeyAsync(NpgsqlConnection connection, Guid item)
        => connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @item", new { item });

    private static async Task<Guid> ConnectionAsync(NpgsqlConnection connection, string name)
    {
        var id = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await connection.ExecuteAsync("UPDATE agent_connection SET name = @name WHERE id = @id", new { id, name });
        return id;
    }

    // The Npgsql commands that ran in a trace started here; opening a connection has an activity without a query text.
    private static async Task<int> CountQueriesAsync(Func<Task> read)
    {
        var commands = new ConcurrentBag<ActivityTraceId>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Npgsql",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.GetTagItem("db.query.text") is not null)
                {
                    commands.Add(activity.TraceId);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        using var trace = new Activity(nameof(CountQueriesAsync)).Start();
        await read();

        return commands.Count(id => id == trace.TraceId);
    }
}

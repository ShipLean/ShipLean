using Dapper;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

[TestFixture]
public class AutomationRunTablesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private FreshDatabase _database = null!;
    private Guid _connectionId;

    [OneTimeSetUp]
    public async Task SetUp()
    {
        _database = await FreshDatabase.CreateAsync();
        await using var connection = await _database.OpenAsync();
        _connectionId = await AgentSessionSeeds.InsertConnectionAsync(connection);
    }

    [OneTimeTearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    [Test]
    public async Task AutomationRuns_WhenMigrated_ShouldAllowOneOpenRunPerItem()
    {
        await using var connection = await _database.OpenAsync();
        var item = await ItemAsync(connection);
        await new AutomationRunRows(item).InsertAsync(connection);

        var error = await Should.ThrowAsync<PostgresException>(() => new AutomationRunRows(item).InsertAsync(connection));

        error.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task AutomationRuns_WhenTheFirstRunHasEnded_ShouldAllowAnother()
    {
        await using var connection = await _database.OpenAsync();
        var item = await ItemAsync(connection);
        await new AutomationRunRows(item).Ended().InsertAsync(connection);

        await new AutomationRunRows(item).InsertAsync(connection);

        (await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM automation_run WHERE work_item_id = @item", new { item })).ShouldBe(2);
    }

    [TestCase(4, true)]
    [TestCase(6, false)]
    public async Task Held_WhenClaimedAndYoungerThanFiveMinutes_ShouldHold(int minutesOld, bool held)
    {
        await using var connection = await _database.OpenAsync();
        var run = await new AutomationRunRows(await ItemAsync(connection)).WithClaimedAt(Now.AddMinutes(-minutesOld)).InsertAsync(connection);

        (await HeldAsync(connection, run)).ShouldBe(held);
    }

    [Test]
    public async Task Held_WhenClaimedAndOlder_ShouldNotHold()
    {
        await using var connection = await _database.OpenAsync();
        var run = await new AutomationRunRows(await ItemAsync(connection)).WithClaimedAt(Now.AddMinutes(-5)).InsertAsync(connection);

        (await HeldAsync(connection, run)).ShouldBeFalse();
    }

    [TestCase("submitted")]
    [TestCase("working")]
    [TestCase("inputRequired")]
    public async Task Held_WhenTheSessionIsLive_ShouldHold(string state)
    {
        await using var connection = await _database.OpenAsync();
        var (run, _, _) = await RunningAsync(connection, state);

        (await HeldAsync(connection, run)).ShouldBeTrue();
    }

    [Test]
    public async Task Held_WhenRunningWithoutASession_ShouldNotHold()
    {
        await using var connection = await _database.OpenAsync();
        var run = await new AutomationRunRows(await ItemAsync(connection)).WithStatus("running").WithClaimedAt(Now).InsertAsync(connection);

        (await HeldAsync(connection, run)).ShouldBeFalse();
    }

    [Test]
    public async Task Held_WhenStopWasRequested_ShouldNotHold()
    {
        await using var connection = await _database.OpenAsync();
        var (run, session, _) = await RunningAsync(connection, "working");
        await connection.ExecuteAsync("UPDATE agent_session SET stop_requested_at = @Now WHERE id = @session", new { Now, session });

        (await HeldAsync(connection, run)).ShouldBeFalse();
    }

    [TestCase("completed")]
    [TestCase("failed")]
    [TestCase("canceled")]
    [TestCase("stale")]
    public async Task Held_WhenTheSessionEndedOrIsStale_ShouldNotHold(string state)
    {
        await using var connection = await _database.OpenAsync();
        var (run, _, _) = await RunningAsync(connection, state);

        (await HeldAsync(connection, run)).ShouldBeFalse();
    }

    [Test]
    public async Task Held_WhenPastLockUntil_ShouldNotHold()
    {
        await using var connection = await _database.OpenAsync();
        var (run, _, _) = await RunningAsync(connection, "working");
        await connection.ExecuteAsync("UPDATE automation_run SET lock_until = @Now WHERE id = @run", new { Now, run });

        (await HeldAsync(connection, run)).ShouldBeFalse();
    }

    [TestCase(1, true)]
    [TestCase(2, false)]
    public async Task Held_WhenSettlingForUnderTwoMinutes_ShouldHold(int minutes, bool held)
    {
        await using var connection = await _database.OpenAsync();
        var run = await new AutomationRunRows(await ItemAsync(connection))
            .WithStatus("settling").WithPhase("finishing").WithClaimedAt(Now.AddHours(-1)).WithSettlingAt(Now.AddMinutes(-minutes))
            .InsertAsync(connection);

        (await HeldAsync(connection, run)).ShouldBe(held);
    }

    [Test]
    public async Task EndAsync_WhenCalledTwice_ShouldEndOnceAndKeepTheFirstReason()
    {
        await using var connection = await _database.OpenAsync();
        var run = await new AutomationRunRows(await ItemAsync(connection)).WithClosing("named", "Review").InsertAsync(connection);

        var first = await InTransactionAsync(connection, t => AutomationRunWrites.EndAsync(t, run, AutomationEndReason.UnknownState, Now, null, null, AgentStartBlock.AtCapacity));
        var second = await InTransactionAsync(connection, t => AutomationRunWrites.EndAsync(t, run, AutomationEndReason.Failed, Now.AddMinutes(1), null, null, null));

        (first, second).ShouldBe((true, false));
        (await RowAsync(connection, run)).ShouldBe(new RunRow("ended", "starting", "unknownState", "atCapacity", "named", "Review", null, Now.UtcDateTime));
    }

    [Test]
    public async Task EndClaimedAsync_WhenTheRunIsRunning_ShouldLeaveIt()
    {
        await using var connection = await _database.OpenAsync();
        var (running, _, _) = await RunningAsync(connection, "working");
        var claimed = await new AutomationRunRows(await ItemAsync(connection)).InsertAsync(connection);

        var left = await InTransactionAsync(connection, t => AutomationRunWrites.EndClaimedAsync(t, running, AgentStartBlock.LiveSession, Now));
        var ended = await InTransactionAsync(connection, t => AutomationRunWrites.EndClaimedAsync(t, claimed, AgentStartBlock.LiveSession, Now));

        (left, ended).ShouldBe((false, true));
        (await RowAsync(connection, running)).Status.ShouldBe("running");
        (await RowAsync(connection, claimed)).ShouldBe(new RunRow("ended", "starting", "notStarted", "liveSession", null, null, null, Now.UtcDateTime));
    }

    [Test]
    public async Task MarkRunning_WhenTheRunIsNoLongerClaimed_ShouldLeaveIt()
    {
        await using var connection = await _database.OpenAsync();
        var item = await ItemAsync(connection);
        var session = await SessionAsync(connection, item, "submitted");
        var claimed = await new AutomationRunRows(item).InsertAsync(connection);
        var ended = await new AutomationRunRows(await ItemAsync(connection)).Ended().InsertAsync(connection);

        var started = await InTransactionAsync(connection, t => AutomationRunWrites.MarkRunningAsync(t, claimed, session));
        var late = await InTransactionAsync(connection, t => AutomationRunWrites.MarkRunningAsync(t, ended, session));

        (started, late).ShouldBe((true, false));
        (await connection.ExecuteScalarAsync<Guid?>("SELECT session_id FROM automation_run WHERE id = @claimed", new { claimed })).ShouldBe(session);
        (await RowAsync(connection, claimed)).Status.ShouldBe("running");
    }

    [TestCase("None", "none", null)]
    [TestCase("Named", "named", "Review")]
    [TestCase("Unreadable", "unreadable", null)]
    public async Task MarkSettling_WhenEachClosingKind_ShouldKeepIt(string kind, string stored, string? name)
    {
        await using var connection = await _database.OpenAsync();
        var (run, session, _) = await RunningAsync(connection, "completed");
        var closing = new ClosingState(Enum.Parse<ClosingStateKind>(kind), name, "Done.");

        await InTransactionAsync(connection, async t =>
        {
            await AutomationRunWrites.MarkSettlingAsync(t, session, closing, Now);
            await AutomationRunWrites.MarkSettlingAsync(t, session, closing, Now.AddMinutes(1));
            return true;
        });

        (await RowAsync(connection, run)).ShouldBe(new RunRow("settling", "finishing", null, null, stored, name, Now.UtcDateTime, null));
    }

    [Test]
    public async Task MarkSettling_WhenTheRunHasEnded_ShouldKeepOnlyTheClosingFields()
    {
        await using var connection = await _database.OpenAsync();
        var item = await ItemAsync(connection);
        var session = await SessionAsync(connection, item, "completed");
        var run = await new AutomationRunRows(item).WithSession(session).WithPhase("working").Ended("stopped", Now).InsertAsync(connection);

        await InTransactionAsync(connection, async t =>
        {
            await AutomationRunWrites.MarkSettlingAsync(t, session, new ClosingState(ClosingStateKind.Named, "Review", "Done."), Now.AddMinutes(1));
            return true;
        });

        (await RowAsync(connection, run)).ShouldBe(new RunRow("ended", "working", "stopped", null, "named", "Review", null, Now.UtcDateTime));
    }

    [TestCase("working", "working")]
    [TestCase("inputRequired", "waiting")]
    public async Task MovePhase_WhenTheSessionMovedOn_ShouldReturnTheItemOnce(string state, string phase)
    {
        await using var connection = await _database.OpenAsync();
        var (run, session, item) = await RunningAsync(connection, state);

        var first = await AutomationRunWrites.MovePhaseAsync(connection, session);
        var second = await AutomationRunWrites.MovePhaseAsync(connection, session);

        (first, second).ShouldBe((item, null));
        (await RowAsync(connection, run)).Phase.ShouldBe(phase);
    }

    [Test]
    public async Task MovePhase_WhenTheRunIsSettling_ShouldStayFinishing()
    {
        await using var connection = await _database.OpenAsync();
        var item = await ItemAsync(connection);
        var session = await SessionAsync(connection, item, "working");
        var run = await new AutomationRunRows(item).WithSession(session).WithStatus("settling").WithPhase("finishing").WithSettlingAt(Now).InsertAsync(connection);

        var moved = await AutomationRunWrites.MovePhaseAsync(connection, session);

        moved.ShouldBeNull();
        (await RowAsync(connection, run)).Phase.ShouldBe("finishing");
    }

    [Test]
    public async Task MovePhase_WhenTheSessionStateIsNotYetCommitted_ShouldWaitAndUseTheCommittedState()
    {
        await using var connection = await _database.OpenAsync();
        var (run, session, item) = await RunningAsync(connection, "working");
        await using var writer = await _database.OpenAsync();
        await using var change = await writer.BeginTransactionAsync();
        await writer.ExecuteAsync("UPDATE agent_session SET state = 'inputRequired' WHERE id = @session", new { session }, change);

        var moving = AutomationRunWrites.MovePhaseAsync(connection, session);
        await WaitUntilBlockedByAsync(writer.ProcessID, moving);
        await change.CommitAsync();

        (await moving).ShouldBe(item);
        (await RowAsync(connection, run)).Phase.ShouldBe("waiting");
    }

    // Polls pg_stat_activity (a round trip each, no sleep) until a backend waits on a lock that blocker holds.
    private async Task WaitUntilBlockedByAsync(int blocker, Task paused)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var probe = await _database.OpenAsync();
        while (!await probe.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE @blocker = ANY(pg_blocking_pids(pid)))", new { blocker }, cancellationToken: timeout.Token)))
        {
            paused.IsCompleted.ShouldBeFalse("the phase moved without waiting for the session's state change");
        }
    }

    private static Task<Guid> ItemAsync(NpgsqlConnection connection) => new WorkItemBuilder(SeedIds.Projects.Ship).InsertAsync(connection);

    private Task<Guid> SessionAsync(NpgsqlConnection connection, Guid item, string state)
        => new AgentSessionSeeds(item, _connectionId).WithState(state).InsertAsync(connection);

    // A run claimed an hour ago, so only its session can make it hold.
    private async Task<(Guid Run, Guid Session, Guid Item)> RunningAsync(NpgsqlConnection connection, string sessionState)
    {
        var item = await ItemAsync(connection);
        var session = await SessionAsync(connection, item, sessionState);
        var run = await new AutomationRunRows(item).WithStatus("running").WithSession(session).WithClaimedAt(Now.AddHours(-1)).InsertAsync(connection);
        return (run, session, item);
    }

    private static Task<bool> HeldAsync(NpgsqlConnection connection, Guid run)
        => connection.ExecuteScalarAsync<bool>(
            $"SELECT {AutomationRunSql.Held} FROM automation_run r LEFT JOIN agent_session s ON s.id = r.session_id WHERE r.id = @run", new { run, now = Now });

    private static async Task<bool> InTransactionAsync(NpgsqlConnection connection, Func<NpgsqlTransaction, Task<bool>> write)
    {
        await using var transaction = await connection.BeginTransactionAsync();
        var result = await write(transaction);
        await transaction.CommitAsync();
        return result;
    }

    private static Task<RunRow> RowAsync(NpgsqlConnection connection, Guid run)
        => connection.QuerySingleAsync<RunRow>(
            """
            SELECT status, phase, end_reason AS endReason, block, closing_kind AS closingKind, next_state_text AS nextStateText,
                   settling_at AS settlingAt, ended_at AS endedAt
            FROM automation_run WHERE id = @run
            """,
            new { run });

    private sealed record RunRow(string Status, string Phase, string? EndReason, string? Block, string? ClosingKind, string? NextStateText, DateTime? SettlingAt, DateTime? EndedAt);
}

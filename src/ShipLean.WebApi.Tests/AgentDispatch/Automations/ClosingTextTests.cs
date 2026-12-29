using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// What an agent's final answer leaves behind on a session an automation started: the closing fields on the run and a comment
// without the block, posted before anyone is told the session ended. The settler is a double, so the run stays as the answer
// left it.
public class ClosingTextTests : ApiFixture
{
    private const string Block = "```shiplean-state\nResolved\n```";

    private readonly CommentsAtEndHooks _atEnd = new();
    private Guid _claude;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IAutomationSettler>();
        services.AddSingleton<IAutomationSettler, IdleSettler>();
        services.RemoveAll<IAgentSessionEndHooks>();
        services.AddSingleton<IAgentSessionEndHooks>(_atEnd);
    };

    [OneTimeSetUp]
    public async Task ArrangeConnectionAsync()
    {
        _atEnd.ConnectionString = ConnectionString;
        await using var connection = await OpenDatabaseAsync();
        _claude = await AgentSessionSeeds.InsertConnectionAsync(connection);
    }

    [Test]
    public async Task Response_WhenItEndsWithTheBlock_ShouldPostTheCommentWithoutIt()
    {
        var (item, session, run) = await ArrangeAsync();
        var body = $"I did it.\n\n{Block}\n";

        await ReportAsync(session, "response", body);

        (await CommentsAsync(item)).ShouldBe(["I did it."]);
        (await RunAsync(run)).ShouldBe(("settling", "finishing", "named", "Resolved"));
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<string>("SELECT body FROM agent_activity WHERE session_id = @session", new { session })).ShouldBe(body);
        (await connection.QuerySingleAsync<string>("SELECT state FROM agent_session WHERE id = @session", new { session })).ShouldBe("completed");
    }

    [Test]
    public async Task Response_WhenItWasOnlyTheBlock_ShouldPostNoComment()
    {
        var (item, session, run) = await ArrangeAsync();

        await ReportAsync(session, "response", Block);

        (await CommentsAsync(item)).ShouldBeEmpty();
        (await RunAsync(run)).Kind.ShouldBe("named");
    }

    [Test]
    public async Task Response_WhenItHasNoBlock_ShouldMarkTheRunAndPostTheWholeBody()
    {
        var (item, session, run) = await ArrangeAsync();

        await ReportAsync(session, "response", "Nothing to move.");

        (await CommentsAsync(item)).ShouldBe(["Nothing to move."]);
        (await RunAsync(run)).ShouldBe(("settling", "finishing", "none", null));
    }

    [Test]
    public async Task Response_WhenTheSessionWasStartedByHand_ShouldKeepTheBlockInTheComment()
    {
        var (item, session, _) = await ArrangeAsync(withRun: false);

        await ReportAsync(session, "response", $"I did it.\n\n{Block}");

        (await CommentsAsync(item)).ShouldBe([$"I did it.\n\n{Block}"]);
    }

    [Test]
    public async Task Response_WhenStopWasPressed_ShouldMarkNothingAndStripTheBlock()
    {
        var (item, session, run) = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE id = @session", new { session });

        await ReportAsync(session, "response", $"Stopped.\n\n{Block}");

        (await CommentsAsync(item)).ShouldBe(["Stopped."]);
        (await RunAsync(run)).ShouldBe(("running", "working", null, null));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Response_WhenTheSessionHasARun_ShouldPostTheCommentBeforeItSettles(bool withRun)
    {
        var (item, session, _) = await ArrangeAsync(withRun: withRun);

        await ReportAsync(session, "response", "Done.");

        // The end hooks run inside the notification that finishes a run. Without a run the order stays as it was.
        _atEnd.CommentsSeenBy(session).ShouldBe(withRun ? 1 : 0);
        (await CommentsAsync(item)).Count.ShouldBe(1);
    }

    [Test]
    public async Task Response_WhenTheRunHadAlreadyEnded_ShouldStripTheBlockAndMoveNothing()
    {
        var (item, session, run) = await ArrangeAsync(sessionState: "stale", ended: true);

        await ReportAsync(session, "response", $"Late.\n\n{Block}");

        (await CommentsAsync(item)).ShouldBe(["Late."]);
        (await RunAsync(run)).ShouldBe(("ended", "working", "named", "Resolved"));
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<Guid>("SELECT state_id FROM work_item WHERE id = @item", new { item })).ShouldBe(SeedIds.States.Ship.StoryActive);
    }

    private async Task<(Guid Item, Guid Session, Guid Run)> ArrangeAsync(bool withRun = true, string sessionState = "working", bool ended = false)
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).WithState(SeedIds.States.Ship.StoryActive).InsertAsync(connection);
        var session = await new AgentSessionSeeds(item, _claude).WithState(sessionState).InsertAsync(connection);
        if (!withRun)
        {
            return (item, session, Guid.Empty);
        }

        var row = new AutomationRunRows(item).WithSession(session).WithStatus("running").WithPhase("working");
        if (ended)
        {
            row.Ended("stale");
        }

        return (item, session, await row.InsertAsync(connection));
    }

    private async Task ReportAsync(Guid session, string type, string body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(_claude, "Claude"), new AgentActivityCreate(session, type, body, null, null, null, false, null, null));
    }

    private async Task<IReadOnlyList<string>> CommentsAsync(Guid item)
    {
        await using var connection = await OpenDatabaseAsync();
        return [.. await connection.QueryAsync<string>("SELECT body FROM comment WHERE work_item_id = @item ORDER BY created_at", new { item })];
    }

    private async Task<(string Status, string Phase, string? Kind, string? Name)> RunAsync(Guid run)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<(string, string, string?, string?)>(
            "SELECT status, phase, closing_kind, next_state_text FROM automation_run WHERE id = @run", new { run });
    }

    private sealed class IdleSettler : IAutomationSettler
    {
        public Task SettleForSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SettleAsync(Guid runId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    // How many comments the session's item had when the notification of its end ran the hooks.
    private sealed class CommentsAtEndHooks : IAgentSessionEndHooks
    {
        public string ConnectionString { get; set; } = "";

        private readonly Dictionary<Guid, int> _seen = [];

        public int CommentsSeenBy(Guid session) => _seen[session];

        public async Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken)
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            _seen[session.SessionId] = await connection.ExecuteScalarAsync<int>(
                "SELECT count(*)::int FROM comment c JOIN agent_session s ON s.work_item_id = c.work_item_id WHERE s.id = @SessionId", new { session.SessionId });
        }
    }
}

using System.Threading.Channels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.AgentDispatch.Transports;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// What a change to a run's session does to the run: its phase while the session is live, one settle once it is over. The rows are
// arranged by hand and the settler is a double, so nothing here ends a run.
[TestFixture]
public class AutomationReleaseTests : ApiFixture
{
    private readonly RecordingAutomationSettler _settler = new();
    private readonly RecordingEndHooks _hooks = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddSingleton<IAutomationSettler>(_settler);
        services.AddSingleton<IAutomationStarter>(new RecordingAutomationStarter());
        services.AddSingleton<IAgentSessionEndHooks>(_hooks);
    };

    private AgentSessionNotifier Notifier => Host.Services.GetRequiredService<AgentSessionNotifier>();

    [SetUp]
    public void ForgetEarlierCalls() => _settler.Clear();

    [TestCase("completed")]
    [TestCase("failed")]
    [TestCase("canceled")]
    [TestCase("stale")]
    [TestCase("unreachable")]
    public async Task Session_WhenItEnds_ShouldSettleItsRunOnce(string way)
    {
        await using var database = await OpenDatabaseAsync();
        var run = await RunningAsync(database, "working");

        await EndAsync(database, run, way);

        _settler.Sessions.Count(session => session == run.SessionId).ShouldBe(1);
    }

    [Test]
    public async Task Stop_WhenPressed_ShouldSettleTheRunAtOnce()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await RunningAsync(database, "working");
        await using var scope = Host.Services.CreateAsyncScope();

        var outcome = await scope.ServiceProvider.GetRequiredService<AgentPrompter>().StopAsync(run.ItemId, SeedIds.Users.Joel, CancellationToken.None);

        outcome.ShouldBe(AgentPromptOutcome.Queued);
        _settler.Sessions.ShouldBe([run.SessionId]);
        (await database.QuerySingleAsync<string>("SELECT state FROM agent_session WHERE id = @SessionId", run)).ShouldBe("working");
    }

    [Test]
    public async Task Session_WhenTheAgentAsksForInput_ShouldAnnounceWaiting()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await RunningAsync(database, "working");
        using var events = new EventTap(Host.Services.GetRequiredService<IProjectEvents>());

        await ReportAsync(run, "elicitation", "Which branch?");

        var published = await events.DrainAsync();
        published.OfType<StateLockChanged>().ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            changed => changed.WorkItemId.ShouldBe(run.ItemId),
            changed => changed.ProjectId.ShouldBe(SeedIds.Projects.Ship),
            changed => changed.Locked.ShouldBeTrue());
        (await PhaseAsync(database, run)).ShouldBe("waiting");
        _settler.Sessions.ShouldBeEmpty();
    }

    [Test]
    public async Task Session_WhenItWritesTenActivities_ShouldAnnounceTheLockOnce()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await RunningAsync(database, "submitted", "starting");
        using var events = new EventTap(Host.Services.GetRequiredService<IProjectEvents>());

        foreach (var line in Enumerable.Range(1, 10))
        {
            await ReportAsync(run, "thought", $"Line {line}.");
        }

        var published = await events.DrainAsync();
        published.OfType<AgentSessionChanged>().Count(changed => changed.SessionId == run.SessionId).ShouldBe(10);
        published.OfType<StateLockChanged>().Count(changed => changed.WorkItemId == run.ItemId).ShouldBe(1);
        (await PhaseAsync(database, run)).ShouldBe("working");
    }

    [Test]
    public async Task Notifier_WhenSettlingThrows_ShouldStillRunTheEndHooks()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await RunningAsync(database, "completed");
        _settler.OnSettle = _ => throw new TaskCanceledException("The settler timed out.");

        await Notifier.ChangedAsync(run.SessionId, "completed");

        _settler.Sessions.ShouldBe([run.SessionId]);
        _hooks.Ended.Count(ended => ended.SessionId == run.SessionId).ShouldBe(1);
    }

    [Test]
    public async Task RitualSession_WhenItEnds_ShouldTouchNoRun()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await RunningAsync(database, "working");
        var ritualId = await new RitualSeeds(SeedIds.Projects.Ship).InsertAsync(database);
        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(database);
        var ritualSession = await AgentSessionSeeds.ForRitual(ritualId, connectionId).WithState("completed").InsertAsync(database);

        await Notifier.ChangedAsync(ritualSession, "completed");

        _settler.Sessions.ShouldBeEmpty();
        (await PhaseAsync(database, run)).ShouldBe("working");
    }

    private async Task EndAsync(NpgsqlConnection database, Run run, string way)
    {
        switch (way)
        {
            case "completed":
                await ReportAsync(run, "response", "Done.");
                break;
            case "failed":
                await ReportAsync(run, "error", "It broke.");
                break;
            case "canceled":
                await database.ExecuteAsync("UPDATE agent_session SET state = 'canceled', ended_at = now() WHERE id = @SessionId", run);
                await Notifier.ChangedAsync(run.SessionId, "canceled");
                break;
            case "stale":
                await database.ExecuteAsync("UPDATE agent_session SET last_activity_at = now() - interval '2 hours' WHERE id = @SessionId", run);
                await Host.Services.GetRequiredService<AgentStaleSweeper>().SweepAsync(CancellationToken.None);
                break;
            case "unreachable":
                await database.ExecuteAsync("UPDATE agent_connection SET type = 'cursor-cloud' WHERE id = @ConnectionId", run);
                await database.ExecuteAsync("UPDATE agent_session SET run_started_at = now() - interval '2 hours' WHERE id = @SessionId", run);
                await Host.Services.GetRequiredService<AgentUnreachableSweeper>().SweepAsync(CancellationToken.None);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(way), way, "Not a way a session ends.");
        }
    }

    private async Task ReportAsync(Run run, string type, string body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(run.ConnectionId, "Relay"), new AgentActivityCreate(run.SessionId, type, body, null, null, null, false, null, null));
    }

    private static Task<string> PhaseAsync(NpgsqlConnection database, Run run)
        => database.QuerySingleAsync<string>("SELECT phase FROM automation_run WHERE id = @RunId", run);

    // A story on a connection of its own, with a session in the given state and a running run on it.
    private static async Task<Run> RunningAsync(NpgsqlConnection database, string sessionState, string phase = "working")
    {
        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(database);
        var itemId = await new WorkItemBuilder(SeedIds.Projects.Ship).InsertAsync(database);
        var sessionId = await new AgentSessionSeeds(itemId, connectionId).WithState(sessionState).InsertAsync(database);
        var runId = await new AutomationRunRows(itemId).WithStatus("running").WithPhase(phase).WithSession(sessionId).WithConnection(connectionId).InsertAsync(database);
        return new Run(connectionId, itemId, sessionId, runId);
    }

    private sealed record Run(Guid ConnectionId, Guid ItemId, Guid SessionId, Guid RunId);

    // Everything the bus delivered, in order: DrainAsync publishes a marker and reads up to it, so nothing published before it is missed.
    internal sealed class EventTap : IDisposable
    {
        private readonly Channel<ProjectEvent> _delivered = Channel.CreateUnbounded<ProjectEvent>();
        private readonly IProjectEvents _events;
        private readonly IDisposable _subscription;

        public EventTap(IProjectEvents events)
        {
            _events = events;
            _subscription = events.Subscribe(null, delivered => _delivered.Writer.WriteAsync(delivered).AsTask());
        }

        public async Task<IReadOnlyList<ProjectEvent>> DrainAsync()
        {
            var marker = Guid.NewGuid();
            await _events.PublishAsync(new StateLockChanged(marker, Guid.Empty, false));
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            List<ProjectEvent> seen = [];
            await foreach (var delivered in _delivered.Reader.ReadAllAsync(limit.Token))
            {
                if (delivered.ProjectId == marker)
                {
                    break;
                }

                seen.Add(delivered);
            }

            return seen;
        }

        public void Dispose() => _subscription.Dispose();
    }
}

using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// The passes of the automation sweep, on rows arranged by hand with a double for the starter and the settler. The test host runs no
// background sweep, so each test drives a sweeper of its own.
[TestFixture]
public class AutomationSweeperTests : ApiFixture
{
    private readonly RecordingAutomationSettler _settler = new();
    private readonly RecordingAutomationStarter _starter = new();
    private AutomationSweeper _sweeper = null!;
    private Guid _connection;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddSingleton<IAutomationSettler>(_settler);
        services.AddSingleton<IAutomationStarter>(_starter);
    };

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [OneTimeSetUp]
    public async Task ArrangeConnectionAsync()
    {
        await using var database = await OpenDatabaseAsync();
        _connection = await AgentSessionSeeds.InsertConnectionAsync(database);
    }

    [SetUp]
    public async Task StartCleanAsync()
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE automation_run SET status = 'ended', ended_at = now(), end_reason = 'stayed' WHERE ended_at IS NULL");
        _settler.Clear();
        _starter.Clear();
        Usage.Clear();
        _sweeper = ActivatorUtilities.CreateInstance<AutomationSweeper>(Host.Services);
    }

    [Test]
    public async Task Sweep_WhenAStartWasLost_ShouldStartItAgain()
    {
        await using var database = await OpenDatabaseAsync();
        var lost = await ClaimedAsync(database, TimeSpan.FromSeconds(31));
        var older = await ClaimedAsync(database, TimeSpan.FromMinutes(4));
        await ClaimedAsync(database, TimeSpan.FromSeconds(5));

        await SweepAsync();

        _starter.Runs.ShouldBe([older.RunId, lost.RunId]);
        _settler.Runs.ShouldBeEmpty();
    }

    [Test]
    public async Task Sweep_WhenAClaimIsFiveMinutesOld_ShouldGiveItUp()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ClaimedAsync(database, TimeSpan.FromSeconds(301), depth: 2);
        using var events = new AutomationReleaseTests.EventTap(Host.Services.GetRequiredService<IProjectEvents>());

        await SweepAsync();
        await SweepAsync();

        (await RowAsync(database, run.RunId)).ShouldBe(("ended", "notStarted"));
        var changed = (await events.DrainAsync()).OfType<StateLockChanged>().ShouldHaveSingleItem();
        (changed.ProjectId, changed.WorkItemId, changed.Locked).ShouldBe((SeedIds.Projects.Ship, run.ItemId, false));
        var tracked = Usage.Events.Where(e => e.Name == UsageEventNames.AutomationFinished).ShouldHaveSingleItem();
        tracked.ProjectId.ShouldBe(SeedIds.Projects.Ship);
        (tracked.Properties[UsageProps.AutomationOutcome], tracked.Properties[UsageProps.ChainDepth]).ShouldBe(((object)"notStarted", (object)2));
        _starter.Runs.ShouldBeEmpty();
    }

    [Test]
    public async Task Sweep_WhenTheStartCommitsWhileGivingUp_ShouldLeaveTheRunRunning()
    {
        await using var database = await OpenDatabaseAsync();
        await RunningAsync(database, "completed", TimeSpan.FromMinutes(10));
        var late = await ClaimedAsync(database, TimeSpan.FromMinutes(6));
        var session = await new AgentSessionSeeds(late.ItemId, _connection).WithState("working").InsertAsync(database);
        using var events = new AutomationReleaseTests.EventTap(Host.Services.GetRequiredService<IProjectEvents>());
        // The pass has read the late run as claimed; its start commits while the run before it is being settled.
        _settler.OnSettle = async _ =>
        {
            await using var other = await OpenDatabaseAsync();
            await other.ExecuteAsync("UPDATE automation_run SET status = 'running', session_id = @session WHERE id = @RunId", new { session, late.RunId });
        };

        await SweepAsync();

        (await RowAsync(database, late.RunId)).ShouldBe(("running", null));
        (await events.DrainAsync()).OfType<StateLockChanged>().ShouldBeEmpty();
        Usage.Events.Where(e => e.Name == UsageEventNames.AutomationFinished).ShouldBeEmpty();
    }

    [Test]
    public async Task Sweep_WhenARunIsPast24Hours_ShouldSettleIt()
    {
        await using var database = await OpenDatabaseAsync();
        var expired = await RunningAsync(database, "inputRequired", TimeSpan.FromHours(25));
        await RunningAsync(database, "inputRequired", TimeSpan.FromHours(23));

        await SweepAsync();

        _settler.Runs.ShouldBe([expired]);
    }

    [TestCase("completed", false)]
    [TestCase("failed", false)]
    [TestCase("canceled", false)]
    [TestCase("stale", false)]
    [TestCase("submitted", true)]
    [TestCase("working", true)]
    [TestCase("inputRequired", true)]
    public async Task Sweep_WhenTheSessionIsOverOrAskedToStop_ShouldSettleTheRun(string sessionState, bool askedToStop)
    {
        await using var database = await OpenDatabaseAsync();
        var run = await RunningAsync(database, sessionState, TimeSpan.FromMinutes(1));
        if (askedToStop)
        {
            await database.ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE id = (SELECT session_id FROM automation_run WHERE id = @run)", new { run });
        }

        await SweepAsync();

        _settler.Runs.ShouldBe([run]);
    }

    [TestCase("submitted")]
    [TestCase("working")]
    [TestCase("inputRequired")]
    public async Task Sweep_WhenTheSessionIsLive_ShouldLeaveTheRun(string sessionState)
    {
        await using var database = await OpenDatabaseAsync();
        await RunningAsync(database, sessionState, TimeSpan.FromHours(1));

        await SweepAsync();

        _settler.Runs.ShouldBeEmpty();
    }

    // The agent's comment is posted before its run is settled, so a fresh settle is left to the one doing it.
    [Test]
    public async Task Sweep_WhenARunHasBeenSettlingForOverAMinute_ShouldSettleItAgain()
    {
        await using var database = await OpenDatabaseAsync();
        var stuck = await SettlingAsync(database, TimeSpan.FromSeconds(61));
        await SettlingAsync(database, TimeSpan.FromSeconds(20));

        await SweepAsync();

        _settler.Runs.ShouldBe([stuck]);
    }

    [Test]
    public async Task Sweep_WhenOneRunThrows_ShouldGoOnWithTheNext()
    {
        await using var database = await OpenDatabaseAsync();
        var first = await RunningAsync(database, "completed", TimeSpan.FromMinutes(2));
        var second = await RunningAsync(database, "completed", TimeSpan.FromMinutes(1));
        _settler.OnSettle = run => run == first ? throw new TaskCanceledException("The settle timed out.") : Task.CompletedTask;

        await SweepAsync();

        _settler.Runs.ShouldBe([first, second]);
    }

    [Test]
    public async Task Sweep_WhenAHundredRunsKeepFailing_ShouldStillReachTheNext()
    {
        await using var database = await OpenDatabaseAsync();
        List<Guid> failing = [];
        foreach (var age in Enumerable.Range(0, 100))
        {
            failing.Add(await RunningAsync(database, "completed", TimeSpan.FromHours(2) - TimeSpan.FromSeconds(age)));
        }

        var newer = await RunningAsync(database, "completed", TimeSpan.FromMinutes(1));
        _settler.OnSettle = run => run == newer ? Task.CompletedTask : throw new InvalidOperationException("This run cannot be settled.");

        await SweepAsync();
        var firstPass = _settler.Runs.ToList();
        await SweepAsync();

        firstPass.ShouldBe(failing);
        _settler.Runs.Skip(100).Count().ShouldBe(100);
        _settler.Runs.Skip(100).First().ShouldBe(newer);
    }

    [Test]
    public async Task Service_WhenThirtySecondsPass_ShouldSweepAgain()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ClaimedAsync(database, TimeSpan.FromMinutes(1));
        var clock = new FakeTimeProvider();
        using var service = new AutomationSweepService(_sweeper, clock, NullLogger<AutomationSweepService>.Instance);

        await service.StartAsync(CancellationToken.None);
        var first = await _starter.NextAsync();
        clock.Advance(TimeSpan.FromSeconds(30));
        var second = await _starter.NextAsync();
        await service.StopAsync(CancellationToken.None);

        (first, second).ShouldBe((run.RunId, run.RunId));
    }

    [Test]
    public void Services_WhenAdded_ShouldHostTheSweepButNotInTheTestHost()
    {
        var services = new ServiceCollection();

        new AutomationSweepServices().AddServices(services, new ConfigurationBuilder().Build());

        services.ShouldContain(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AutomationSweepService));
        Host.Services.GetServices<IHostedService>().ShouldNotContain(hosted => hosted is AutomationSweepService);
    }

    private Task SweepAsync() => _sweeper.SweepAsync(CancellationToken.None);

    private static DateTimeOffset Ago(TimeSpan age) => TimeProvider.System.GetUtcNow() - age;

    private static Task<Guid> ItemAsync(NpgsqlConnection database) => new WorkItemBuilder(SeedIds.Projects.Ship).InsertAsync(database);

    private static async Task<(Guid RunId, Guid ItemId)> ClaimedAsync(NpgsqlConnection database, TimeSpan age, int depth = 1)
    {
        var item = await ItemAsync(database);
        return (await new AutomationRunRows(item).WithClaimedAt(Ago(age)).WithChain(depth).InsertAsync(database), item);
    }

    private async Task<Guid> RunningAsync(NpgsqlConnection database, string sessionState, TimeSpan age)
    {
        var item = await ItemAsync(database);
        var session = await new AgentSessionSeeds(item, _connection).WithState(sessionState).InsertAsync(database);
        return await new AutomationRunRows(item).WithStatus("running").WithSession(session).WithClaimedAt(Ago(age)).InsertAsync(database);
    }

    private async Task<Guid> SettlingAsync(NpgsqlConnection database, TimeSpan settling)
    {
        var item = await ItemAsync(database);
        var session = await new AgentSessionSeeds(item, _connection).WithState("completed").InsertAsync(database);
        return await new AutomationRunRows(item).WithStatus("settling").WithSession(session).WithClaimedAt(Ago(TimeSpan.FromMinutes(5))).WithSettlingAt(Ago(settling)).InsertAsync(database);
    }

    private static Task<(string Status, string? EndReason)> RowAsync(NpgsqlConnection database, Guid runId)
        => database.QuerySingleAsync<(string, string?)>("SELECT status, end_reason FROM automation_run WHERE id = @runId", new { runId });
}

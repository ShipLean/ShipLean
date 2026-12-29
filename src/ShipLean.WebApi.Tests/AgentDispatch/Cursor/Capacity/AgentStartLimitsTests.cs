using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Projects;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Logging;
using ShipLean.WebApi.Tests.Instance.AgentConnections;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Capacity;

// D8: a Cursor connection's cap on live implement and demo sessions per project, over real sessions and the real starter.
[TestFixture]
public class AgentStartLimitsTests : ApiFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private readonly CursorDispatchArrange.Doubles _doubles = new(Start);

    private readonly RecordedLogs _logs = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        _doubles.Services(services);
        services.RemoveAll<ILoggerFactory>();
        services.AddSingleton<ILoggerFactory>(_logs);
        services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AgentDispatchSubscriber)));
    };

    private readonly Channel<(ProjectEvent Event, Exception? Failure)> _handled = Channel.CreateUnbounded<(ProjectEvent, Exception?)>();
    private IDisposable _probe = null!;

    // The host's own subscriber is removed and the same AgentTrigger is subscribed here, so the test waits for exactly the move it caused.
    [OneTimeSetUp]
    public void Probe()
    {
        var trigger = Host.Services.GetRequiredService<AgentTrigger>();
        _probe = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(null, async projectEvent =>
        {
            Exception? failure = null;
            try
            {
                await trigger.HandleAsync(projectEvent, CancellationToken.None);
            }
            catch (Exception failed)
            {
                failure = failed;
            }

            _handled.Writer.TryWrite((projectEvent, failure));
        });
    }

    [OneTimeTearDown]
    public void StopProbe() => _probe.Dispose();

    private async Task HandledAsync(Guid workItemId)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (true)
        {
            var (projectEvent, failure) = await _handled.Reader.ReadAsync(timeout.Token);
            if (failure is not null)
            {
                throw failure;
            }

            if (projectEvent is WorkItemUpdated updated && updated.Id == workItemId)
            {
                return;
            }
        }
    }

    private IAgentStartLimits Limits => Host.Services.GetRequiredService<IAgentStartLimits>();

    private async Task<AgentConnection> ConnectionAsync(Guid id)
        => (await Host.Services.GetRequiredService<IAgentConnections>().GetAsync(id))!;

    // The arranged project has one live implement session; this adds more on new items of the project (or of another project for the same connection).
    private async Task AddSessionsAsync(
        NpgsqlConnection database, AgentDispatchArrange project, Guid connectionId, int count, string mode = "implement", string state = "working")
    {
        for (var i = 0; i < count; i++)
        {
            var item = await project.CreateItemAsync(Api);
            await database.ExecuteAsync(
                """
                INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, mode, design_name)
                VALUES (@id, @itemId, @connectionId, @state, 'https://github.com/ShipLean/ShipLean.git', 'develop', now(), @creator, now(), @mode, @designName)
                """,
                new { id = Guid.NewGuid(), itemId = item.Id, connectionId, state, creator = SeedIds.Users.Joel, mode, designName = mode == "design" ? "screen" : null });
        }
    }

    [Test]
    public async Task CheckAsync_WhenTheProjectIsBelowItsCap_ShouldAllowTheStart()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 3));
        await AddSessionsAsync(database, arranged.Project, arranged.ConnectionId, 1);

        var block = await Limits.CheckAsync(arranged.Project.Project.Id, await ConnectionAsync(arranged.ConnectionId), CancellationToken.None);

        block.ShouldBeNull();
    }

    [Test]
    public async Task CheckAsync_WhenTheProjectHasCapLiveSessions_ShouldAnswerAtCapacity()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 3));
        await AddSessionsAsync(database, arranged.Project, arranged.ConnectionId, 1);
        await AddSessionsAsync(database, arranged.Project, arranged.ConnectionId, 1, mode: "demo", state: "inputRequired");

        var block = await Limits.CheckAsync(arranged.Project.Project.Id, await ConnectionAsync(arranged.ConnectionId), CancellationToken.None);

        block.ShouldBe(AgentStartBlock.AtCapacity);
    }

    [Test]
    public async Task CheckAsync_WhenTheOtherSessionsAreEndedOrDesign_ShouldNotCountThem()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 2));
        await AddSessionsAsync(database, arranged.Project, arranged.ConnectionId, 1, state: "completed");
        await AddSessionsAsync(database, arranged.Project, arranged.ConnectionId, 1, state: "failed");
        await AddSessionsAsync(database, arranged.Project, arranged.ConnectionId, 1, mode: "design");

        var block = await Limits.CheckAsync(arranged.Project.Project.Id, await ConnectionAsync(arranged.ConnectionId), CancellationToken.None);

        block.ShouldBeNull();
    }

    [Test]
    public async Task CheckAsync_WhenAnotherProjectIsFull_ShouldNotCountItsSessions()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 2));
        var other = await AgentDispatchArrange.CreateAsync(database, Api, connection: false);
        await AddSessionsAsync(database, other, arranged.ConnectionId, 4);

        var ours = await Limits.CheckAsync(arranged.Project.Project.Id, await ConnectionAsync(arranged.ConnectionId), CancellationToken.None);
        var theirs = await Limits.CheckAsync(other.Project.Id, await ConnectionAsync(arranged.ConnectionId), CancellationToken.None);

        (ours, theirs).ShouldBe((null, AgentStartBlock.AtCapacity));
    }

    [Test]
    public async Task CheckAsync_WhenTheConnectionIsLinearCompatible_ShouldNeverCap()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        await AddSessionsAsync(database, arranged, arranged.ConnectionId!.Value, 8);

        var block = await Limits.CheckAsync(arranged.Project.Id, await ConnectionAsync(arranged.ConnectionId.Value), CancellationToken.None);

        block.ShouldBeNull();
    }

    [Test]
    public async Task StartAsync_WhenTheProjectIsAtItsCap_ShouldRefuseWithAtCapacityAndOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 1));
        var item = await arranged.Project.CreateItemAsync(Api);

        using var response = await Api.PostJsonAsync($"api/work-items/{item.Id}/agent-session");

        var text = await response.Content.ReadAsStringAsync();
        (response.StatusCode, text.Contains(AgentStartMessages.For(AgentStartBlock.AtCapacity), StringComparison.Ordinal), (await AgentDispatchArrange.SessionsAsync(database, item.Id)).Count)
            .ShouldBe((HttpStatusCode.BadRequest, true, 0), text);
    }

    [Test]
    public async Task Move_WhenABoardAutomationMeetsTheCap_ShouldOpenNoSessionAndLogOneAtCapacityWarning()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 1));
        await AgentDispatchArrange.AddTransitionAsync(database, arranged.Project.Project.Id, WorkItemTypeId.Story, null, arranged.Project.Active);
        var item = await arranged.Project.CreateItemAsync(Api);

        await AgentDispatchArrange.MoveAsync(Api, item.Id, item.Revision, arranged.Project.Active);

        await HandledAsync(item.Id);
        var warnings = _logs.Events.Where(e => e.StartsWith("Warning ShipLean", StringComparison.Ordinal) && e.Contains("AutomationStarter", StringComparison.Ordinal) && e.Contains("AtCapacity", StringComparison.Ordinal) && e.Contains(item.Id.ToString(), StringComparison.Ordinal)).ToArray();

        (warnings.Length, (await AgentDispatchArrange.SessionsAsync(database, item.Id)).Count).ShouldBe((1, 0), string.Join('\n', _logs.Events));
    }

    [Test]
    public async Task Availability_WhenTheItemHasALiveSessionAndTheProjectIsAtItsCap_ShouldAnswerLiveSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 1));

        var plan = await Host.Services.GetRequiredService<AgentSessionStarter>().PlanAsync(arranged.ItemId, null, null, CancellationToken.None);

        plan.Block.ShouldBe(AgentStartBlock.LiveSession);
    }

    [Test]
    public async Task Put_WhenAutomaticDemosAreSavedWhileTheConnectionIsFull_ShouldSaveThem()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 1));

        using var response = await Api.PutJsonAsync($"api/projects/{arranged.Project.Project.Id}/demo-settings", new { automatic = true, environment = "Run it." });

        var text = await response.Content.ReadAsStringAsync();
        (response.StatusCode, JsonDocument.Parse(text).RootElement.GetProperty("automatic").GetBoolean()).ShouldBe((HttpStatusCode.OK, true), text);
    }
}

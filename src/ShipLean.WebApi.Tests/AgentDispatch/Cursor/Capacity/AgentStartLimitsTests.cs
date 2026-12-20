using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Instance.AgentConnections;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Capacity;

// D8: a Cursor connection's cap on live implement and demo sessions per project, over real sessions and the real starter.
[TestFixture]
public class AgentStartLimitsTests : ApiFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private readonly CursorDispatchArrange.Doubles _doubles = new(Start);

    protected override Action<IServiceCollection>? ConfigureTestServices => _doubles.Services;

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
    public async Task StartAsync_WhenABoardAutomationMeetsTheCap_ShouldRefuseTheSameWay()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, new CursorConnectionSettings(MaxLiveSessionsPerProject: 1));
        var item = await arranged.Project.CreateItemAsync(Api);

        var outcome = await Host.Services.GetRequiredService<AgentSessionStarter>().StartAsync(
            item.Id, CursorDispatchArrange.CreatorId, null, null, new AgentTransitionInput("New", "Active"), CancellationToken.None);

        (outcome.Block, outcome.SessionId, (await AgentDispatchArrange.SessionsAsync(database, item.Id)).Count).ShouldBe((AgentStartBlock.AtCapacity, null, 0));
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

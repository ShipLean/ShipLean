using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.AgentDispatch.Transports;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

[TestFixture]
public class CursorDispatchArrangeTests : ApiFixture
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly CursorDispatchArrange.Doubles _doubles = new(Start);
    private readonly RecordingAgentTransport _cursorTransport = new(AgentConnectionTypes.CursorCloud, new AgentSendResult.Sent(null));

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        _doubles.Services(services);
        services.AddSingleton<IAgentTransport>(_cursorTransport);
    };

    [Test]
    public async Task CreateAsync_WhenArranged_ShouldBuildACursorConnectionAndALiveSessionOnIt()
    {
        await using var database = await OpenDatabaseAsync();

        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services);

        var connection = await Host.Services.GetRequiredService<IAgentConnections>().GetAsync(arranged.ConnectionId);
        connection.ShouldNotBeNull().Type.ShouldBe(AgentConnectionTypes.CursorCloud);
        connection.ApiKey.ShouldBe(CursorDispatchArrange.ApiKey);
        connection.Cursor.ShouldBe(new CursorConnectionSettings());
        var session = await database.QuerySingleAsync<(Guid ConnectionId, string State)>(
            "SELECT connection_id, state FROM agent_session WHERE id = @id", new { id = arranged.SessionId });
        session.ConnectionId.ShouldBe(arranged.ConnectionId);
        session.State.ShouldBe("working");
    }

    [Test]
    public async Task CreateAsync_WhenExternalIdsGiven_ShouldSetThemOnTheSession()
    {
        await using var database = await OpenDatabaseAsync();

        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, externalAgentId: "bc-1", externalRunId: "run-1", runStartedAt: Start);

        var session = await database.QuerySingleAsync<(string AgentId, string RunId, DateTimeOffset StartedAt)>(
            "SELECT external_agent_id, external_run_id, run_started_at FROM agent_session WHERE id = @id", new { id = arranged.SessionId });
        session.ShouldBe(("bc-1", "run-1", Start));
    }

    [Test]
    public async Task RunDueAsync_WhenTheArrangedSessionHasAQueuedDelivery_ShouldRouteItToTheCursorTransport()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await CursorDispatchArrange.CreateAsync(database, Api, Host.Services, state: "submitted", queueCreated: true);

        await Host.Services.GetRequiredService<AgentDeliverer>().RunDueAsync(CancellationToken.None);

        var row = _cursorTransport.Sent.Where(r => r.SessionId == arranged.SessionId).ShouldHaveSingleItem();
        row.ConnectionId.ShouldBe(arranged.ConnectionId);
    }

    [Test]
    public async Task MintSubTokenAsync_WhenTheTestClockAdvances_ShouldExpireRelativeToTheTestClock()
    {
        _doubles.Clock.Advance(TimeSpan.FromDays(2));

        var token = await _doubles.Api.MintSubTokenAsync(new CursorCall("https://api.cursor.com", "k"), "ana@example.com");

        token.ExpiresAt.ShouldBe(Start.AddDays(2).AddHours(1));
    }

    [Test]
    public void Services_WhenHostStarted_ShouldRegisterTheDoublesTheTestPassed()
    {
        Host.Services.GetRequiredService<ICursorAgentsApi>().ShouldBeSameAs(_doubles.Api);
        Host.Services.GetRequiredService<TimeProvider>().ShouldBeSameAs(_doubles.Clock);
    }
}

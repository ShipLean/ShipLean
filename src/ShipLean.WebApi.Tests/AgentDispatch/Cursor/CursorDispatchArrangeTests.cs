using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

[TestFixture]
public class CursorDispatchArrangeTests : ApiFixture
{
    private readonly FakeCursorApi _api = new();
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Start);

    protected override Action<IServiceCollection>? ConfigureTestServices => CursorDispatchArrange.Services(_api, _clock);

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
    public void Services_WhenHostStarted_ShouldRegisterTheDoublesTheTestPassed()
    {
        Host.Services.GetRequiredService<ICursorAgentsApi>().ShouldBeSameAs(_api);
        Host.Services.GetRequiredService<TimeProvider>().ShouldBeSameAs(_clock);
    }
}

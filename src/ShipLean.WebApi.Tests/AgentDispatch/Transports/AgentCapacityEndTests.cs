using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// A transport that answers Capacity ends the session failed with the end reason capacity: one attempt, no retry.
[TestFixture]
public class AgentCapacityEndTests : ApiFixture
{
    private const string Reason = "No worker is free in pool build-farm.";

    private readonly RecordingAgentTransport _cursor = new(AgentConnectionTypes.CursorCloud, new AgentSendResult.Capacity(Reason));

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IAgentTransport>(_cursor);

    [SetUp]
    public async Task SetAside()
    {
        await using var database = await OpenDatabaseAsync();
        await SeamArrange.SetPendingAsideAsync(database);
    }

    [Test]
    public async Task RunDue_WhenATransportReturnsCapacity_ShouldEndTheSessionFailedWithoutRetry()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, sessionId) = await SeamArrange.OpenSessionAsync(database, Api, AgentConnectionTypes.CursorCloud);
        var deliverer = Host.Services.GetRequiredService<AgentDeliverer>();

        await deliverer.RunDueAsync(CancellationToken.None);
        await deliverer.RunDueAsync(CancellationToken.None);

        var session = await database.QuerySingleAsync<(string State, string? Reason, string? Detail)>(
            "SELECT state, end_reason, end_detail FROM agent_session WHERE id = @sessionId", new { sessionId });
        session.ShouldBe(("failed", AgentEndReasons.Capacity, Reason));
        _cursor.Sent.Count(r => r.SessionId == sessionId).ShouldBe(1);
        var attempts = await database.QueryAsync<(int Attempt, string? Error, DateTimeOffset? Next)>(
            "SELECT a.attempt, a.error, a.next_attempt_at FROM agent_delivery_attempt a JOIN agent_delivery d ON d.id = a.delivery_id WHERE d.session_id = @sessionId", new { sessionId });
        attempts.ShouldHaveSingleItem().ShouldBe((1, Reason, null));
        (await database.QuerySingleAsync<string>("SELECT status FROM agent_delivery WHERE session_id = @sessionId", new { sessionId })).ShouldBe("failed");
        AgentEndText.For(session.Reason!, session.Detail).ShouldBe($"The agent platform had no room: {Reason}");
    }
}

using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorStopTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenStop_ShouldCancelTheRunThenArchiveAndEndTheSessionCanceled()
    {
        var arranged = await ArrangeAsync(externalAgentId: "bc-stop-1", externalRunId: "run-1");
        await using var database = await OpenDatabaseAsync();
        var before = Finishes();

        var result = await Transport.SendAsync(CommentRow(arranged, body: string.Empty, signal: "stop"), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Sent(null));
        // The end hook asks Cursor about the run before archiving (D28): the canned answer is FINISHED, so it cancels nothing a second time.
        CallOrder("bc-stop-1").ShouldBe([nameof(ICursorAgentsApi.CancelRunAsync), nameof(ICursorAgentsApi.GetRunAsync), nameof(ICursorAgentsApi.ArchiveAsync)]);
        (await SessionStateAsync(database, arranged)).ShouldBe(("canceled", AgentEndReasons.Canceled));
        Finishes().ShouldBe(before + 1);
    }

    [Test]
    public async Task SendAsync_WhenStopEndsTheSession_ShouldFailItsOtherPendingDeliveries()
    {
        var arranged = await ArrangeAsync(externalAgentId: "bc-stop-2", externalRunId: "run-1");
        await using var database = await OpenDatabaseAsync();
        var pending = await PendingDeliveryAsync(database, arranged);

        await Transport.SendAsync(CommentRow(arranged, body: string.Empty, signal: "stop"), await ConnectionAsync(arranged), CancellationToken.None);

        (await database.QuerySingleAsync<string>("SELECT status FROM agent_delivery WHERE id = @pending", new { pending })).ShouldBe("failed");
    }

    [TestCase("completed")]
    [TestCase("stale")]
    public async Task SendAsync_WhenStopFindsTheSessionAlreadyEndedOrStale_ShouldKeepItsStateAndTrackNoFinish(string state)
    {
        var arranged = await ArrangeAsync(state: state, externalAgentId: $"bc-stop-{state}", externalRunId: "run-1");
        await using var database = await OpenDatabaseAsync();
        var pending = await PendingDeliveryAsync(database, arranged);
        var before = Finishes();

        await Transport.SendAsync(CommentRow(arranged, body: string.Empty, signal: "stop"), await ConnectionAsync(arranged), CancellationToken.None);

        (await SessionStateAsync(database, arranged)).State.ShouldBe(state);
        Finishes().ShouldBe(before);
        (await database.QuerySingleAsync<string>("SELECT status FROM agent_delivery WHERE id = @pending", new { pending })).ShouldBe("pending");
    }

    private int Finishes() => ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events.Count(e => e.Name == UsageEventNames.AgentSessionFinished);

    private static async Task<Guid> PendingDeliveryAsync(Npgsql.NpgsqlConnection database, CursorDispatchArrange arranged)
    {
        var id = Guid.NewGuid();
        await database.ExecuteAsync(
            """
            INSERT INTO agent_delivery (id, session_id, seq, action, body, attempts, next_attempt_at, status, created_at)
            VALUES (@id, @sessionId, 9, 'prompted', '{"action":"prompted"}'::jsonb, 0, to_timestamp(0), 'pending', now())
            """,
            new { id, sessionId = arranged.SessionId });
        return id;
    }
}

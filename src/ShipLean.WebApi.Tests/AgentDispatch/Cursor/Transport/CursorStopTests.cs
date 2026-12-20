using Dapper;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorStopTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenStop_ShouldCancelTheRunThenArchiveAndEndTheSessionCanceled()
    {
        var arranged = await ArrangeAsync(externalAgentId: "bc-stop-1", externalRunId: "run-1");
        await using var database = await OpenDatabaseAsync();

        var result = await Transport.SendAsync(CommentRow(arranged, body: string.Empty, signal: "stop"), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Sent(null));
        CallOrder("bc-stop-1").ShouldBe([nameof(ICursorAgentsApi.CancelRunAsync), nameof(ICursorAgentsApi.ArchiveAsync)]);
        (await SessionStateAsync(database, arranged)).ShouldBe(("canceled", AgentEndReasons.Canceled));
    }
}

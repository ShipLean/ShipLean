using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorAuthRetryTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_When401_ShouldForgetTheSubTokenAndTryOnceMore()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        Doubles.Api.Script(
            nameof(ICursorAgentsApi.CreateAgentAsync),
            new CursorApiException(401, "expired", CursorRefusalKind.Auth),
            new CursorAgentCreated(AgentIdOf(arranged), "run-1", "https://cursor.com/agents/x"));
        var mintsBefore = Doubles.Api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync)).Count;

        var result = await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Sent(null));
        CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).Count.ShouldBe(2);
        (Doubles.Api.CallsTo(nameof(ICursorAgentsApi.MintSubTokenAsync)).Count - mintsBefore).ShouldBe(2);
    }
}

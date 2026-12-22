using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorRefusedMintTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenCursorWontMintForThePerson_ShouldFailWithThePlainReasonAndCreateNothing()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        Doubles.Api.Refuse(nameof(ICursorAgentsApi.MintSubTokenAsync), 403, "forbidden: missing scope crsr_test_key_0001");

        var result = await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        var failed = result.ShouldBeOfType<AgentSendResult.Failed>();
        failed.Error.ShouldBe("joel@shiplean.local must be an active member of the Cursor team, and the connection's key must have the agent scope.");
        CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).ShouldBeEmpty();
    }
}

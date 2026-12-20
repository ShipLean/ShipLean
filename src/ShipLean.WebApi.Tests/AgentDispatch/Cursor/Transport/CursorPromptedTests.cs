using Dapper;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorPromptedTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenTheRunHasFinished_ShouldUnarchiveThenStartANewRun()
    {
        var arranged = await ArrangeAsync(externalAgentId: "bc-prompted-1", externalRunId: "run-1");
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("FINISHED", null));
        var agentId = "bc-prompted-1";

        var result = await Transport.SendAsync(CommentRow(arranged, "Use the new endpoint."), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Sent(null));
        CallOrder(agentId).ShouldBe([nameof(ICursorAgentsApi.GetRunAsync), nameof(ICursorAgentsApi.UnarchiveAsync), nameof(ICursorAgentsApi.CreateRunAsync)]);
        ((CursorRunCreate)CallsFor(nameof(ICursorAgentsApi.CreateRunAsync), agentId).Single().Arguments[1]).ShouldBe(new CursorRunCreate("Use the new endpoint.", false));
        (await SessionLinksAsync(arranged)).RunId.ShouldBe("run-2");
    }

    [Test]
    public async Task SendAsync_WhenARunIsActive_ShouldSteerItWithoutUnarchiving()
    {
        var arranged = await ArrangeAsync(externalAgentId: "bc-prompted-2", externalRunId: "run-1");
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorRun("RUNNING", null));
        var agentId = "bc-prompted-2";

        await Transport.SendAsync(CommentRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        CallOrder(agentId).ShouldBe([nameof(ICursorAgentsApi.GetRunAsync), nameof(ICursorAgentsApi.CreateRunAsync)]);
        ((CursorRunCreate)CallsFor(nameof(ICursorAgentsApi.CreateRunAsync), agentId).Single().Arguments[1]).Steer.ShouldBeTrue();
        (await SessionLinksAsync(arranged)).RunId.ShouldBe("run-1");
    }
}

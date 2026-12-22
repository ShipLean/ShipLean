using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

[TestFixture]
internal class CursorArchiveOnEndTests : CursorTransportFixture
{
    [TestCase("completed")]
    [TestCase("failed")]
    [TestCase("canceled")]
    [TestCase("stale")]
    public async Task SessionEndedAsync_WhenTheSessionEnds_ShouldArchiveTheAgentOnce(string state)
    {
        var agentId = $"bc-end-{state}";
        var arranged = await ArrangeAsync(state: state, externalAgentId: agentId, externalRunId: "run-1");

        await Transport.SessionEndedAsync(new AgentEndedSession(arranged.SessionId, arranged.ConnectionId, agentId, "run-1", state), CancellationToken.None);

        var archive = CallsFor(nameof(ICursorAgentsApi.ArchiveAsync), agentId).ShouldHaveSingleItem();
        archive.Call.BearerToken.ShouldBe(ShipLean.TestSupport.Cursor.CursorWire.SubToken);
    }

    [Test]
    public async Task SessionEndedAsync_WhenTheSessionNeverGotAnAgent_ShouldCallNothing()
    {
        var arranged = await ArrangeAsync(state: "failed");
        var before = Doubles.Api.Calls.Count;

        await Transport.SessionEndedAsync(new AgentEndedSession(arranged.SessionId, arranged.ConnectionId, null, null, "failed"), CancellationToken.None);

        Doubles.Api.Calls.Count.ShouldBe(before);
    }
}

[TestFixture]
internal class CursorEndTwiceTests : CursorTransportFixture
{
    [Test]
    public async Task SessionEndedAsync_WhenCalledAgainAfterTheAgentIsArchived_ShouldNotThrow()
    {
        var arranged = await ArrangeAsync(state: "stale", externalAgentId: "bc-twice", externalRunId: "run-1");
        var ended = new AgentEndedSession(arranged.SessionId, arranged.ConnectionId, "bc-twice", "run-1", "stale");
        await Transport.SessionEndedAsync(ended, CancellationToken.None);
        Doubles.Api.Script(nameof(ICursorAgentsApi.ArchiveAsync), new CursorApiException(409, "already archived", CursorRefusalKind.Other));

        await Transport.SessionEndedAsync(ended with { State = "completed" }, CancellationToken.None);

        CallsFor(nameof(ICursorAgentsApi.ArchiveAsync), "bc-twice").Count.ShouldBe(2);
    }
}

[TestFixture]
internal class CursorEndFailureTests : CursorTransportFixture
{
    [Test]
    public async Task SessionEndedAsync_WhenCursorsAnswerHoldsTheKey_ShouldThrowWithoutTheKey()
    {
        var arranged = await ArrangeAsync(state: "failed", externalAgentId: "bc-leak", externalRunId: "run-1");
        Doubles.Api.Script(nameof(ICursorAgentsApi.ArchiveAsync), new CursorApiException(500, $"boom {CursorDispatchArrange.ApiKey} Bearer {ShipLean.TestSupport.Cursor.CursorWire.SubToken}", CursorRefusalKind.Other));

        var thrown = await Should.ThrowAsync<InvalidOperationException>(
            () => Transport.SessionEndedAsync(new AgentEndedSession(arranged.SessionId, arranged.ConnectionId, "bc-leak", "run-1", "failed"), CancellationToken.None));

        thrown.ToString().ShouldNotContain(CursorDispatchArrange.ApiKey);
        thrown.ToString().ShouldNotContain(ShipLean.TestSupport.Cursor.CursorWire.SubToken);
    }
}

[TestFixture]
internal class CursorBareSubTokenLeakTests : CursorTransportFixture
{
    private const string Echo = $"denied for {ShipLean.TestSupport.Cursor.CursorWire.SubToken}";

    [Test]
    public async Task SessionEndedAsync_WhenCursorEchoesTheSubTokenWithoutBearer_ShouldThrowWithoutIt()
    {
        var arranged = await ArrangeAsync(state: "failed", externalAgentId: "bc-leak-bare", externalRunId: "run-1");
        Doubles.Api.Script(nameof(ICursorAgentsApi.ArchiveAsync), new CursorApiException(500, Echo, CursorRefusalKind.Other));

        var thrown = await Should.ThrowAsync<InvalidOperationException>(
            () => Transport.SessionEndedAsync(new AgentEndedSession(arranged.SessionId, arranged.ConnectionId, "bc-leak-bare", "run-1", "failed"), CancellationToken.None));

        thrown.ToString().ShouldNotContain(ShipLean.TestSupport.Cursor.CursorWire.SubToken);
    }
}

[TestFixture]
internal class CursorBareSubTokenSendLeakTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenCursorEchoesTheSubTokenWithoutBearer_ShouldReturnTextWithoutIt()
    {
        var arranged = await ArrangeAsync(externalAgentId: "bc-leak-send", externalRunId: "run-1");
        Doubles.Api.Script(nameof(ICursorAgentsApi.GetRunAsync), new CursorApiException(500, $"denied for {ShipLean.TestSupport.Cursor.CursorWire.SubToken}", CursorRefusalKind.Other));

        var result = await Transport.SendAsync(CommentRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        var failed = result.ShouldBeOfType<AgentSendResult.Failed>();
        failed.Error.ShouldNotContain(ShipLean.TestSupport.Cursor.CursorWire.SubToken);
        failed.Error.ShouldContain("500");
    }
}

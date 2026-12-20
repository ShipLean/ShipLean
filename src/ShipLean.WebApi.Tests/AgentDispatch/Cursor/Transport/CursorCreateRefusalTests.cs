using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

// A create that Cursor refuses, one fake script per class (the script stays for every test of it): a duplicate is sent, capacity is Capacity.
[TestFixture]
internal class CursorDuplicateCreateTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenCursorAnswers409_ShouldCountItAsSentAndKeepTheAgentId()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        Doubles.Api.Script(nameof(ICursorAgentsApi.CreateAgentAsync), new CursorApiException(409, "exists", CursorRefusalKind.Duplicate));

        var result = await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Sent(null));
        (await SessionLinksAsync(arranged)).AgentId.ShouldBe(AgentIdOf(arranged));
    }
}

[TestFixture]
internal class CursorCapacityTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenTheClassifierSaysCapacity_ShouldReturnCapacityWithoutRetrying()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        Doubles.Api.Script(nameof(ICursorAgentsApi.CreateAgentAsync), new CursorApiException(429, "Worker limit reached for pool build-farm", CursorRefusalKind.Capacity));

        var result = await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Capacity("Worker limit reached for pool build-farm"));
        CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).Count.ShouldBe(1);
    }
}

[TestFixture]
internal class CursorTransientTests : CursorTransportFixture
{
    [Test]
    public async Task SendAsync_WhenTheFirstTryIsTransient_ShouldTryOnceMoreAndBeSent()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        Doubles.Api.Script(
            nameof(ICursorAgentsApi.CreateAgentAsync),
            new CursorApiException(503, "busy", CursorRefusalKind.Transient),
            new CursorAgentCreated(AgentIdOf(arranged), "run-1", null));

        var result = await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        result.ShouldBe(new AgentSendResult.Sent(null));
        CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).Count.ShouldBe(2);
    }

    [Test]
    public async Task SendAsync_WhenBothTriesAreTransient_ShouldFailAfterExactlyTwoCalls()
    {
        var arranged = await ArrangeAsync(state: "submitted");
        Doubles.Api.Script(nameof(ICursorAgentsApi.CreateAgentAsync), new CursorApiException(503, "busy crsr_test_key_0001", CursorRefusalKind.Transient));

        var result = await Transport.SendAsync(CreatedRow(arranged), await ConnectionAsync(arranged), CancellationToken.None);

        var failed = result.ShouldBeOfType<AgentSendResult.Failed>();
        failed.Status.ShouldBe(503);
        failed.Error.ShouldNotContain(CursorDispatchArrange.ApiKey);
        CallsFor(nameof(ICursorAgentsApi.CreateAgentAsync), AgentIdOf(arranged)).Count.ShouldBe(2);
    }
}

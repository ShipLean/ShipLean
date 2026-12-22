using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// AgentDeliverer picks the transport by the connection's type: a linear-compatible session still gets the signed webhook, a cursor-cloud one goes to the
// cursor transport. The cursor transport is a double here, so the test says nothing of what the real one sends.
[TestFixture]
public class AgentTransportSelectionTests : ApiFixture
{
    private readonly RecordingAgentTransport _cursor = new(AgentConnectionTypes.CursorCloud, new AgentSendResult.Sent(null));

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IAgentTransport>(_cursor);

    [SetUp]
    public async Task SetAside()
    {
        await using var database = await OpenDatabaseAsync();
        await SeamArrange.SetPendingAsideAsync(database);
    }

    [Test]
    public async Task RunDue_WhenTheConnectionIsLinearCompatible_ShouldSendTheSignedWebhookAndNotUseTheCursorTransport()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, sessionId) = await SeamArrange.OpenSessionAsync(database, Api);
        using var receiver = new StubReceiver();
        var deliverer = new AgentDeliverer(
            Host.Services.GetRequiredService<NpgsqlDataSource>(),
            Host.Services.GetRequiredService<IAgentConnections>(),
            new StubHttpClientFactory(receiver.Client()),
            Host.Services.GetRequiredService<AgentSessionNotifier>(),
            Host.Services.GetRequiredService<IAgentDeliveryAttempts>(),
            TimeProvider.System,
            NullLogger<AgentDeliverer>.Instance);

        await deliverer.RunDueAsync(CancellationToken.None);

        var sent = receiver.Requests.ShouldHaveSingleItem();
        sent.Headers.ContainsKey("Linear-Signature").ShouldBeTrue();
        _cursor.Sent.Where(row => row.SessionId == sessionId).ShouldBeEmpty();
    }

    [Test]
    public async Task RunDue_WhenTheConnectionIsCursorCloud_ShouldHandTheDeliveryToTheCursorTransport()
    {
        await using var database = await OpenDatabaseAsync();
        var (arranged, _, sessionId) = await SeamArrange.OpenSessionAsync(database, Api, AgentConnectionTypes.CursorCloud);

        await Host.Services.GetRequiredService<AgentDeliverer>().RunDueAsync(CancellationToken.None);

        var row = _cursor.Sent.Where(r => r.SessionId == sessionId).ShouldHaveSingleItem();
        (row.Action, row.ConnectionId).ShouldBe(("created", arranged.ConnectionId!.Value));
        (await database.QuerySingleAsync<string>("SELECT status FROM agent_delivery WHERE id = @id", new { row.Id })).ShouldBe("sent");
    }

    [Test]
    public void Transports_WhenResolved_ShouldIncludeOneForEachConnectionType()
    {
        var types = Host.Services.GetServices<IAgentTransport>().Select(t => t.GetType()).ToList();

        types.ShouldContain(typeof(LinearWebhookTransport));
        types.ShouldContain(typeof(CursorAgentTransport));
    }
}

using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections.Cursor;

// instance.agent_connection_created carries the connection's type, so Cursor adds can be counted next to relay adds.
[TestFixture]
public class AgentConnectionCreatedUsageTests : CursorAdminFixture
{
    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private UsageEvent Created(string source) => Recorder.Events.Where(e => e.Name == UsageEventNames.InstanceAgentConnectionCreated && e.Source == source).ShouldHaveSingleItem();

    [Test]
    public async Task Create_WhenCursor_ShouldTrackTheCursorType()
    {
        Recorder.Clear();

        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body($"Usage {Guid.NewGuid():N}", NewKey()));

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        Created("api:AgentConnections.Create").Properties.GetValueOrDefault(UsageProps.ConnectionType).ShouldBe(AgentConnectionTypes.CursorCloud);
    }

    [Test]
    public async Task Create_WhenRelay_ShouldTrackTheRelayType()
    {
        Recorder.Clear();

        await AgentConnectionsWire.CreateAsync(Api, $"Relay usage {Guid.NewGuid():N}");

        Created("api:AgentConnections.Create").Properties.GetValueOrDefault(UsageProps.ConnectionType).ShouldBe(AgentConnectionTypes.LinearCompatible);
    }

    [Test]
    public async Task Create_WhenTheTypeIsUnknown_ShouldRefuseItOnTypeAndTrackNoType()
    {
        Recorder.Clear();

        using var response = await Api.PostJsonAsync(AgentConnectionsWire.Route, Body($"Unknown {Guid.NewGuid():N}", NewKey(), type: "foo"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Field.ShouldBe("type");
        Recorder.Events.Where(e => e.Name == UsageEventNames.InstanceAgentConnectionCreated).Select(e => e.Properties.GetValueOrDefault(UsageProps.ConnectionType)).ShouldNotContain("foo");
    }
}

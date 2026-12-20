using System.Net;
using System.Text.Json;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Agents;
using ShipLean.TestSupport.AgentReceiver;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// An instance admin adds an agent connection whose receiver is a real loopback socket answering 502 (a relay that refuses the signed ping), opens
// Instance settings > Agents and presses Test connection. The row says what the receiver answered, 502 BadGateway, and the receiver got one signed ping.
[TestFixture]
public class AgentConnectionHealthJourneyTests : SeededAcceptanceTest
{
    private static readonly Dictionary<string, string> Client = new() { ["X-ShipLean-Client"] = "agent-connection-health-journey" };

    private async Task<JsonElement> ApiAsync(string method, string path, object? body = null)
    {
        var options = new APIRequestContextOptions { Method = method, Headers = Client, DataObject = body };
        var response = await Page.Context.APIRequest.FetchAsync(path, options);
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue(text);
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    [Test]
    public async Task TestConnection_WhenReceiverRefuses_ShouldShowTheStatus()
    {
        // Arrange: a receiver that answers 502, and a connection pointing at it.
        await using var receiver = new TestAgentReceiver(HttpStatusCode.BadGateway);
        var issued = await ApiAsync("POST", "/api/instance/agent-connections", new { name = "Refusing relay", receiverUrl = receiver.Url });
        var signingSecret = issued.GetProperty("signingSecret").GetString()!;

        // Act: Test connection on the row.
        var agents = new InstanceAgentsScreen(Page);
        await agents.OpenAsync();
        var row = agents.Rows;
        await Expect(row).ToHaveCountAsync(1);
        await InstanceAgentsScreen.TestConnection(row).ClickAsync();

        // Assert: the row shows the status the receiver answered, not an all-clear, and the receiver got one signed ping.
        var result = InstanceAgentsScreen.TestResult(row);
        await Expect(result).ToHaveTextAsync("Answered 502 BadGateway");
        await Expect(InstanceAgentsScreen.TestConnection(row)).ToBeEnabledAsync();
        receiver.Received.ShouldHaveSingleItem().IsSignedWith(signingSecret).ShouldBeTrue();
    }
}

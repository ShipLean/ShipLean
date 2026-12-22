using System.Text.Json.Nodes;
using ShipLean.Application.Features.AgentDispatch.Relay;
using Shouldly;

namespace ShipLean.WebApi.Tests.AgentDispatch.Relay;

[TestFixture]
public class RelayNoRuntimeTests
{
    [Test]
    public async Task Relay_WhenNoRuntimeIsOnPath_ShouldAnswerEveryCallWithAnErrorNamingTheDevcontainer()
    {
        await using var harness = new RelayHarness();
        var script = new AgentRelayLaunch().For(new Uri("https://unused.example/mcp"), "unused", selfHostedPool: true).Args![1];
        var requests = new[]
        {
            """{"jsonrpc":"2.0","id":1,"method":"initialize"}""",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":"two","method":"tools/call","params":{"id":9}}""",
        };

        var lines = await harness.RunAsync(
            script, [], requests, new Dictionary<string, string> { [AgentRelayLaunch.UrlVariable] = "https://ship.example/mcp" });

        lines.Count.ShouldBe(2);
        JsonNode.Parse(lines[0])!["id"]!.GetValue<int>().ShouldBe(1);
        JsonNode.Parse(lines[1])!["id"]!.GetValue<string>().ShouldBe("two");
        lines.ShouldAllBe(l => JsonNode.Parse(l)!["error"]!["message"]!.GetValue<string>() == AgentRelayScripts.NoRuntimeMessage);
        AgentRelayScripts.NoRuntimeMessage.ShouldContain("devcontainer");
    }

    [Test]
    public async Task Relay_WhenParamsComeBeforeTheTopLevelId_ShouldAnswerUnderTheTopLevelId()
    {
        await using var harness = new RelayHarness();
        var script = new AgentRelayLaunch().For(new Uri("https://unused.example/mcp"), "unused", selfHostedPool: true).Args![1];
        var requests = new[]
        {
            """{"jsonrpc":"2.0","method":"tools/call","params":{"answered_comments":[{"id":"3f2a-guid"}]},"id":7}""",
            """{"jsonrpc":"2.0","method":"tools/call","params":{"name":"x","arguments":{"id":5}},"id":"b"}""",
        };

        var lines = await harness.RunAsync(
            script, [], requests, new Dictionary<string, string> { [AgentRelayLaunch.UrlVariable] = "https://ship.example/mcp" });

        lines.Count.ShouldBe(2);
        JsonNode.Parse(lines[0])!["id"]!.GetValue<int>().ShouldBe(7);
        JsonNode.Parse(lines[1])!["id"]!.GetValue<string>().ShouldBe("b");
    }
}

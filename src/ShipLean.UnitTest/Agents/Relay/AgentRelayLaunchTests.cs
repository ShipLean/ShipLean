using ShipLean.Application.Features.AgentDispatch.Relay;
using Shouldly;

namespace ShipLean.UnitTest.Agents.Relay;

[TestFixture]
public class AgentRelayLaunchTests
{
    private static readonly Uri Url = new("https://ship.example/mcp");
    private const string Token = "shl_as_abc123";

    [Test]
    public void For_WhenPoolIsSet_ShouldLaunchTheStdioRelayWithUrlAndTokenInEnv()
    {
        var server = new AgentRelayLaunch().For(Url, Token, selfHostedPool: true);

        server.Transport.ShouldBe("stdio");
        server.Command.ShouldBe("sh");
        server.Args.ShouldNotBeNull().Count.ShouldBe(2);
        server.Args[0].ShouldBe("-c");
        server.Env.ShouldNotBeNull();
        server.Env["SHIPLEAN_MCP_URL"].ShouldBe(Url.AbsoluteUri);
        server.Env["SHIPLEAN_TOKEN"].ShouldBe(Token);
        server.Env["SHIPLEAN_RELAY_CONNECT_TIMEOUT_MS"].ShouldBe("30000");
        server.Url.ShouldBeNull();
        server.Headers.ShouldBeNull();
    }

    [Test]
    public void For_WhenPoolIsSet_ShouldKeepTheTokenAndUrlOutOfTheArguments()
    {
        var server = new AgentRelayLaunch().For(Url, Token, selfHostedPool: true);

        string.Join(' ', server.Args!).ShouldNotContain(Token);
        string.Join(' ', server.Args!).ShouldNotContain(Url.AbsoluteUri);
    }

    [Test]
    public void For_WhenPoolIsSet_ShouldTryPython3ThenNodeThenCurl()
    {
        var script = new AgentRelayLaunch().For(Url, Token, selfHostedPool: true).Args![1];

        var python = script.IndexOf("exec python3", StringComparison.Ordinal);
        var node = script.IndexOf("exec node", StringComparison.Ordinal);
        var curl = script.IndexOf("command -v curl", StringComparison.Ordinal);
        python.ShouldBeGreaterThan(-1);
        node.ShouldBeGreaterThan(python);
        curl.ShouldBeGreaterThan(node);
        script.ShouldContain("import ssl");
    }

    [Test]
    public void For_WhenNoPool_ShouldLaunchTheHttpFormWithTheBearerHeader()
    {
        var server = new AgentRelayLaunch().For(Url, Token, selfHostedPool: false);

        server.Transport.ShouldBe("http");
        server.Url.ShouldBe(Url.AbsoluteUri);
        server.Headers.ShouldNotBeNull()["Authorization"].ShouldBe($"Bearer {Token}");
        server.Command.ShouldBeNull();
        server.Args.ShouldBeNull();
        server.Env.ShouldBeNull();
    }

    [Test]
    public void Scripts_WhenEmbeddedInSingleQuotes_ShouldContainNoSingleQuote()
    {
        AgentRelayScripts.Python.ShouldNotContain("'");
        AgentRelayScripts.Node.ShouldNotContain("'");
    }
}

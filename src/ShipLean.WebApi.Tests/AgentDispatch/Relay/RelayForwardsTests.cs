using System.Text.Json.Nodes;
using ShipLean.Application.Features.AgentDispatch.Relay;
using Shouldly;

namespace ShipLean.WebApi.Tests.AgentDispatch.Relay;

[TestFixture]
public class RelayForwardsTests
{
    private const string Initialize = """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}""";
    private const string Notified = """{"jsonrpc":"2.0","method":"notifications/initialized"}""";
    private const string Call = """{"jsonrpc":"2.0","id":"c-2","method":"tools/call","params":{"name":"comment"}}""";

    private RelayHarness _harness = null!;

    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        _harness = new RelayHarness();
        await _harness.StartAsync();
    }

    [OneTimeTearDown]
    public async Task TearDownAsync() => await _harness.DisposeAsync();

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenInitializeAndToolsCall_ShouldReturnTheAnswerLines(string runtime)
    {
        RequireRuntime(runtime);

        var lines = await RunAsync(runtime, "/echo", [Initialize, Notified, Call], Trusted());

        lines.Count.ShouldBe(2);
        var first = JsonNode.Parse(lines[0])!;
        first["id"]!.GetValue<int>().ShouldBe(1);
        first["result"]!["method"]!.GetValue<string>().ShouldBe("initialize");
        first["result"]!["authorized"]!.GetValue<bool>().ShouldBeTrue();
        var second = JsonNode.Parse(lines[1])!;
        second["id"]!.GetValue<string>().ShouldBe("c-2");
        second["result"]!["method"]!.GetValue<string>().ShouldBe("tools/call");
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenAnswerIsAnEventStream_ShouldReturnItsDataLine(string runtime)
    {
        RequireRuntime(runtime);

        var lines = await RunAsync(runtime, "/sse", [Initialize], Trusted());

        lines.ShouldBe(["""{"jsonrpc":"2.0","id":1,"result":{}}"""]);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenCertificateIsNotTrusted_ShouldAnswerAnErrorWithoutTheToken(string runtime)
    {
        RequireRuntime(runtime);

        var lines = await RunAsync(runtime, "/echo", [Initialize], new Dictionary<string, string>());

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["error"]!["code"]!.GetValue<int>().ShouldBe(-32000);
        lines[0].ShouldNotContain(RelayHarness.Token);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenHttpsProxyIsSet_ShouldConnectThroughIt(string runtime)
    {
        RequireRuntime(runtime);
        var before = _harness.Connects.Count;
        var env = Trusted();
        env["HTTPS_PROXY"] = _harness.ProxyUrl;
        env["HTTP_PROXY"] = "";

        var lines = await RunAsync(runtime, "/echo", [Initialize], env);

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["result"].ShouldNotBeNull(lines[0]);
        JsonNode.Parse(lines[0])!["result"]!["authorized"]!.GetValue<bool>().ShouldBeTrue();
        _harness.Connects.Count.ShouldBeGreaterThan(before);
        _harness.Connects.Last().ShouldStartWith("CONNECT 127.0.0.1:");
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenNoProxyMatchesTheHost_ShouldGoDirect(string runtime)
    {
        RequireRuntime(runtime);
        var before = _harness.Connects.Count;
        var env = Trusted();
        env["HTTPS_PROXY"] = _harness.ProxyUrl;
        env["NO_PROXY"] = "127.0.0.1";

        var lines = await RunAsync(runtime, "/echo", [Initialize], env);

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["result"]!["authorized"]!.GetValue<bool>().ShouldBeTrue();
        _harness.Connects.Count.ShouldBe(before);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenUrlIsNotHttps_ShouldRefuseAndSendNothing(string runtime)
    {
        RequireRuntime(runtime);
        var hits = _harness.Hits.Count;

        var lines = await RunAsync(runtime, "/echo", [Initialize], Trusted(), url: _harness.Url("/echo").Replace("https://", "http://", StringComparison.Ordinal));

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["error"]!["message"]!.GetValue<string>().ShouldBe(AgentRelayScripts.RefusedUrlMessage);
        _harness.Hits.Count.ShouldBe(hits);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenUrlCarriesCredentials_ShouldRefuseAndSendNothing(string runtime)
    {
        RequireRuntime(runtime);
        var hits = _harness.Hits.Count;

        var lines = await RunAsync(runtime, "/echo", [Initialize], Trusted(), url: _harness.Url("/echo").Replace("https://", "https://user:pw@", StringComparison.Ordinal));

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["error"]!["message"]!.GetValue<string>().ShouldBe(AgentRelayScripts.RefusedUrlMessage);
        _harness.Hits.Count.ShouldBe(hits);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenEndpointRedirects_ShouldNotFollowIt(string runtime)
    {
        RequireRuntime(runtime);
        var before = _harness.Hits.Count(h => h == "target");

        var lines = await RunAsync(runtime, "/redirect", [Initialize], Trusted());

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["error"].ShouldNotBeNull();
        _harness.Hits.Count(h => h == "target").ShouldBe(before);
    }

    private Dictionary<string, string> Trusted() => new() { ["SSL_CERT_FILE"] = _harness.CertFile };

    private async Task<IReadOnlyList<string>> RunAsync(
        string runtime, string path, IReadOnlyList<string> requests, Dictionary<string, string> env, string? url = null)
    {
        var all = new Dictionary<string, string>(env) { [AgentRelayLaunch.UrlVariable] = url ?? _harness.Url(path) };
        var script = new AgentRelayLaunch().For(new Uri("https://unused.example/mcp"), "unused", selfHostedPool: true).Args![1];
        return await _harness.RunAsync(script, [runtime], requests, all);
    }

    private static void RequireRuntime(string runtime)
    {
        Assume.That(RelayHarness.Locate(runtime), Is.Not.Null, $"{runtime} is not installed on this host, so its relay was not exercised.");
    }
}

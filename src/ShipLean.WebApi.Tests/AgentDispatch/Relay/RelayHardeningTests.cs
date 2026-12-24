using System.Text;
using System.Text.Json.Nodes;
using ShipLean.Application.Features.AgentDispatch.Relay;
using Shouldly;

namespace ShipLean.WebApi.Tests.AgentDispatch.Relay;

// SHIP-2833: the hardening items from the SHIP-2695 review.
[TestFixture]
public class RelayHardeningTests
{
    private const string Initialize = """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}""";

    private RelayHarness _harness = null!;
    private string _work = null!;

    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        _harness = new RelayHarness();
        await _harness.StartAsync();
        _work = Directory.CreateTempSubdirectory("relay-hardening").FullName;
    }

    [OneTimeTearDown]
    public async Task TearDownAsync()
    {
        await _harness.DisposeAsync();
        Directory.Delete(_work, recursive: true);
    }

    [Test]
    public async Task Curl_WhenCurlrcAsksForATrace_ShouldNotWriteTheAuthorizationHeaderToDisk()
    {
        RequireRuntime("curl");
        var home = NewDir();
        var trace = Path.Combine(home, "trace.txt");
        await File.WriteAllTextAsync(Path.Combine(home, ".curlrc"), $"trace-ascii = \"{trace}\"\n");

        var lines = await RunAsync("curl", "/echo", [Initialize], Trusted(new() { ["HOME"] = home }));

        JsonNode.Parse(lines.Single())!["result"]!["authorized"]!.GetValue<bool>().ShouldBeTrue();
        File.Exists(trace).ShouldBeFalse();
    }

    [Test]
    public async Task Curl_WhenCurlrcFollowsRedirects_ShouldNotFollowThem()
    {
        RequireRuntime("curl");
        var home = NewDir();
        await File.WriteAllTextAsync(Path.Combine(home, ".curlrc"), "location\n");
        var before = _harness.Hits.Count(h => h == "target");

        var lines = await RunAsync("curl", "/redirect", [Initialize], Trusted(new() { ["HOME"] = home }));

        JsonNode.Parse(lines.Single())!["error"].ShouldNotBeNull();
        _harness.Hits.Count(h => h == "target").ShouldBe(before);
    }

    [Test]
    public async Task Curl_AfterEachCall_ShouldHaveDeletedTheHeaderFile()
    {
        RequireRuntime("curl");
        var tmp = NewDir();
        await using var relay = Start("curl", "/echo", Trusted(new() { ["TMPDIR"] = tmp }));

        await relay.WriteLineAsync(Initialize);
        (await relay.ReadLineAsync()).ShouldNotBeNull();

        Directory.GetFiles(tmp, "h", SearchOption.AllDirectories).ShouldBeEmpty();
        Directory.GetFiles(tmp, "*", SearchOption.AllDirectories).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Curl_WhenTerminated_ShouldRemoveItsTempDirectory()
    {
        RequireRuntime("curl");
        var tmp = NewDir();
        await using var relay = Start("curl", "/echo", Trusted(new() { ["TMPDIR"] = tmp }));
        await relay.WriteLineAsync(Initialize);
        (await relay.ReadLineAsync()).ShouldNotBeNull();
        Directory.GetDirectories(tmp).ShouldNotBeEmpty();

        (await relay.SignalAsync("TERM")).ShouldBeTrue();
        await relay.WaitForExitAsync();

        Directory.GetDirectories(tmp).ShouldBeEmpty();
    }

    [Test]
    public async Task Curl_WhenParamsComeBeforeTheTopLevelId_ShouldAnswerUnderTheTopLevelId()
    {
        RequireRuntime("curl");
        const string request = """{"jsonrpc":"2.0","method":"tools/call","params":{"answered_comments":[{"id":"3f2a-guid"}]},"id":7}""";

        var lines = await RunAsync(
            "curl", "/echo", [request], Trusted(new()), url: _harness.Url("/echo").Replace("https://", "http://", StringComparison.Ordinal));

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["id"]!.GetValue<int>().ShouldBe(7);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenHttpsProxyHasCredentials_ShouldSendProxyAuthorization(string runtime)
    {
        RequireRuntime(runtime);
        var before = _harness.ProxyAuthorizations.Count;
        var env = Trusted(new() { ["HTTPS_PROXY"] = _harness.ProxyUrl.Replace("http://", "http://user:p%40ss@", StringComparison.Ordinal), ["HTTP_PROXY"] = "" });

        var lines = await RunAsync(runtime, "/echo", [Initialize], env);

        JsonNode.Parse(lines.Single())!["result"]!["authorized"]!.GetValue<bool>().ShouldBeTrue();
        _harness.ProxyAuthorizations.Skip(before).ShouldContain("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("user:p@ss")));
    }

    // Holds Node still after it starts TLS, so the server's answer is always waiting when Node hands the socket to the request.
    [Test]
    public async Task Node_WhenTheTlsAnswerArrivesBeforeTheRequestHasItsSocket_ShouldStillSendIt()
    {
        RequireRuntime("node");
        var slowTls = Path.Combine(NewDir(), "slow-tls.js");
        await File.WriteAllTextAsync(
            slowTls,
            """
            const tls = require("tls"), connect = tls.connect;
            tls.connect = (...args) => { const socket = connect(...args); const until = Date.now() + 200; while (Date.now() < until); return socket; };
            """);

        var lines = await RunAsync("node", "/echo", [Initialize], Trusted(new() { ["HTTPS_PROXY"] = _harness.ProxyUrl, ["NODE_OPTIONS"] = $"--require={slowTls}" }));

        JsonNode.Parse(lines.Single())!["result"]!["authorized"]!.GetValue<bool>().ShouldBeTrue();
    }

    [Test]
    public async Task Node_WhenTheProxyNeverAnswersConnect_ShouldTimeOutEachCallAndKeepGoing()
    {
        RequireRuntime("node");
        _harness.ProxySilent = true;
        try
        {
            var env = Trusted(new() { ["HTTPS_PROXY"] = _harness.ProxyUrl, ["SHIPLEAN_RELAY_CONNECT_TIMEOUT_MS"] = "500" });
            await using var relay = Start("node", "/echo", env, TimeSpan.FromSeconds(20));

            await relay.WriteLineAsync(Initialize);
            await relay.WriteLineAsync(Initialize.Replace("\"id\":1", "\"id\":2", StringComparison.Ordinal));

            JsonNode.Parse((await relay.ReadLineAsync())!)!["id"]!.GetValue<int>().ShouldBe(1);
            JsonNode.Parse((await relay.ReadLineAsync())!)!["error"].ShouldNotBeNull();
        }
        finally
        {
            _harness.ProxySilent = false;
        }
    }

    [Test]
    public async Task Node_WhenTheConnectTimeoutIsNotAPositiveInteger_ShouldFallBackToTheDefault()
    {
        RequireRuntime("node");

        var lines = await RunAsync("node", "/echo", [Initialize], Trusted(new() { ["HTTPS_PROXY"] = _harness.ProxyUrl, ["SHIPLEAN_RELAY_CONNECT_TIMEOUT_MS"] = "-5" }));

        JsonNode.Parse(lines.Single())!["result"]!["authorized"]!.GetValue<bool>().ShouldBeTrue();
    }

    [Test]
    public async Task Node_WhenHttpsProxyCannotBeParsed_ShouldAnswerAnErrorAndNotGoDirect()
    {
        RequireRuntime("node");
        var hits = _harness.Hits.Count;

        var lines = await RunAsync("node", "/echo", [Initialize], Trusted(new() { ["HTTPS_PROXY"] = "http://[bad" }));

        lines.Count.ShouldBe(1);
        JsonNode.Parse(lines[0])!["error"]!["code"]!.GetValue<int>().ShouldBe(-32000);
        _harness.Hits.Count.ShouldBe(hits);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenSslCertFileIsMissing_ShouldAnswerAnErrorPerLineInsteadOfCrashing(string runtime)
    {
        RequireRuntime(runtime);
        var hits = _harness.Hits.Count;
        var missing = new Dictionary<string, string> { ["SSL_CERT_FILE"] = Path.Combine(_work, "no-such-ca.pem") };

        var lines = await RunAsync(runtime, "/echo", [Initialize, Initialize.Replace("\"id\":1", "\"id\":2", StringComparison.Ordinal)], missing);

        lines.Count.ShouldBe(2);
        JsonNode.Parse(lines[0])!["id"]!.GetValue<int>().ShouldBe(1);
        JsonNode.Parse(lines[1])!["error"]!["code"]!.GetValue<int>().ShouldBe(-32000);
        lines.ShouldAllBe(l => !l.Contains(RelayHarness.Token));
        _harness.Hits.Count.ShouldBe(hits);
    }

    [TestCase("python3")]
    [TestCase("node")]
    [TestCase("curl")]
    public async Task Relay_WhenTheAnswerIsNotAscii_ShouldWriteItAsUtf8EvenWithAnAsciiStdout(string runtime)
    {
        RequireRuntime(runtime);

        var lines = await RunAsync(runtime, "/unicode", [Initialize], Trusted(new() { ["PYTHONIOENCODING"] = "ascii", ["LC_ALL"] = "C" }));

        JsonNode.Parse(lines.Single())!["result"]!["text"]!.GetValue<string>().ShouldBe("héllo ✓");
    }

    [Test]
    public async Task Harness_WhenTheBoundFires_ShouldKillTheProcess()
    {
        var relay = _harness.Launch("sleep 300", ["sleep"], new Dictionary<string, string>(), TimeSpan.FromSeconds(1));
        var id = relay.Id;

        await Should.ThrowAsync<OperationCanceledException>(async () => await relay.ReadLineAsync());
        await relay.DisposeAsync();

        Should.Throw<ArgumentException>(() => System.Diagnostics.Process.GetProcessById(id));
    }

    [Test]
    public async Task Harness_WhenTheProcessWritesALotToStderr_ShouldNotBlockIt()
    {
        await using var relay = _harness.Launch(
            "head -c 300000 /dev/zero | tr '\\0' x >&2; echo done", [], new Dictionary<string, string>(), TimeSpan.FromSeconds(10));

        (await relay.ReadLineAsync()).ShouldBe("done");
    }

    private string NewDir() => Directory.CreateDirectory(Path.Combine(_work, Guid.NewGuid().ToString("N"))).FullName;

    private Dictionary<string, string> Trusted(Dictionary<string, string> extra)
    {
        extra["SSL_CERT_FILE"] = extra.GetValueOrDefault("SSL_CERT_FILE", _harness.CertFile);
        return extra;
    }

    private static string Script => new AgentRelayLaunch().For(new Uri("https://unused.example/mcp"), "unused", selfHostedPool: true).Args![1];

    private RelayProcess Start(string runtime, string path, Dictionary<string, string> env, TimeSpan? bound = null)
    {
        var all = new Dictionary<string, string>(env) { [AgentRelayLaunch.UrlVariable] = _harness.Url(path) };
        return _harness.Launch(Script, [runtime], all, bound ?? TimeSpan.FromSeconds(30));
    }

    private async Task<IReadOnlyList<string>> RunAsync(
        string runtime, string path, IReadOnlyList<string> requests, Dictionary<string, string> env, string? url = null)
    {
        var all = new Dictionary<string, string>(env) { [AgentRelayLaunch.UrlVariable] = url ?? _harness.Url(path) };
        return await _harness.RunAsync(Script, [runtime], requests, all);
    }

    private static void RequireRuntime(string runtime)
    {
        Assume.That(RelayHarness.Locate(runtime), Is.Not.Null, $"{runtime} is not installed on this host, so its relay was not exercised.");
    }
}

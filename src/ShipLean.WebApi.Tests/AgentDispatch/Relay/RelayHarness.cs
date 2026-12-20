using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShipLean.Application.Features.AgentDispatch.Relay;

namespace ShipLean.WebApi.Tests.AgentDispatch.Relay;

// A stub HTTPS JSON-RPC echo endpoint (not /mcp), a CONNECT-counting proxy and a way to run the relay launcher as a process.
internal sealed class RelayHarness : IAsyncDisposable
{
    public const string Token = "shl_as_relaytoken";

    private readonly string _dir = Directory.CreateTempSubdirectory("relay").FullName;
    private readonly ConcurrentQueue<string> _hits = new();
    private readonly ConcurrentQueue<string> _connects = new();
    private WebApplication? _app;
    private TcpListener? _proxy;
    private X509Certificate2? _serverCert;

    public string CertFile => Path.Combine(_dir, "ca.pem");
    public string EchoUrl { get; private set; } = "";
    public string ProxyUrl { get; private set; } = "";
    public IReadOnlyCollection<string> Hits => _hits;
    public IReadOnlyCollection<string> Connects => _connects;

    public async Task StartAsync()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using var cert = request.CreateSelfSigned(TimeProvider.System.GetUtcNow().AddDays(-1), TimeProvider.System.GetUtcNow().AddDays(1));
        await File.WriteAllTextAsync(CertFile, cert.ExportCertificatePem());
        _serverCert = X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx), null);

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0, l => l.UseHttps(_serverCert)));
        _app = builder.Build();
        _app.MapPost("/echo", async (HttpRequest http) =>
        {
            var body = await new StreamReader(http.Body).ReadToEndAsync();
            _hits.Enqueue("echo");
            var message = JsonNode.Parse(body)!;
            if (message["id"] is null)
            {
                return Results.Accepted();
            }

            var reply = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = message["id"]?.DeepClone(),
                ["result"] = new JsonObject
                {
                    ["method"] = message["method"]?.DeepClone(),
                    ["authorized"] = http.Headers.Authorization == $"Bearer {Token}",
                },
            };
            return Results.Text(reply.ToJsonString(), "application/json");
        });
        _app.MapPost("/sse", async (HttpRequest http) =>
        {
            var message = JsonNode.Parse(await new StreamReader(http.Body).ReadToEndAsync())!;
            return Results.Text($"event: message\ndata: {{\"jsonrpc\":\"2.0\",\"id\":{message["id"]},\"result\":{{}}}}\n\n", "text/event-stream");
        });
        _app.MapPost("/redirect", () =>
        {
            _hits.Enqueue("redirect");
            return Results.Redirect("/target", permanent: false, preserveMethod: true);
        });
        _app.MapPost("/target", () =>
        {
            _hits.Enqueue("target");
            return Results.Text("{}", "application/json");
        });
        await _app.StartAsync();
        var address = _app.Urls.First();
        EchoUrl = address.Replace("[::1]", "127.0.0.1", StringComparison.Ordinal);

        _proxy = new TcpListener(IPAddress.Loopback, 0);
        _proxy.Start();
        ProxyUrl = $"http://127.0.0.1:{((IPEndPoint)_proxy.LocalEndpoint).Port}";
        _ = Task.Run(AcceptProxyAsync);
    }

    public string Url(string path) => EchoUrl.TrimEnd('/') + path;

    public async Task<IReadOnlyList<string>> RunAsync(
        string script, IReadOnlyList<string> toolDirs, IReadOnlyList<string> requests, IReadOnlyDictionary<string, string> env)
    {
        var bin = Path.Combine(_dir, "bin-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(bin);
        foreach (var tool in new[] { "grep", "sed", "head", "tr", "mktemp", "rm", "cat" }.Concat(toolDirs))
        {
            var path = Locate(tool) ?? throw new InvalidOperationException($"{tool} is not on the host");
            File.CreateSymbolicLink(Path.Combine(bin, tool), path);
        }

        var start = new ProcessStartInfo("/bin/sh") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(script);
        start.Environment.Clear();
        start.Environment["PATH"] = bin;
        start.Environment[AgentRelayLaunch.TokenVariable] = Token;
        foreach (var (key, value) in env)
        {
            start.Environment[key] = value;
        }

        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        foreach (var request in requests)
        {
            await process.StandardInput.WriteLineAsync(request);
        }

        process.StandardInput.Close();
        var lines = new List<string>();
        while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
        {
            lines.Add(line);
        }

        await process.WaitForExitAsync(timeout.Token);
        return lines;
    }

    public static string? Locate(string tool)
        => new[] { "/usr/local/bin", "/usr/bin", "/bin" }.Select(d => Path.Combine(d, tool)).FirstOrDefault(File.Exists);

    public async ValueTask DisposeAsync()
    {
        _proxy?.Stop();
        _serverCert?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        Directory.Delete(_dir, recursive: true);
    }

    private async Task AcceptProxyAsync()
    {
        while (true)
        {
            try
            {
                using var client = await _proxy!.AcceptTcpClientAsync();
                using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
                _connects.Enqueue(await reader.ReadLineAsync() ?? "");
                await client.GetStream().WriteAsync("HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\n\r\n"u8.ToArray());
            }
            catch (Exception e) when (e is ObjectDisposedException or SocketException or InvalidOperationException)
            {
                return;
            }
        }
    }
}

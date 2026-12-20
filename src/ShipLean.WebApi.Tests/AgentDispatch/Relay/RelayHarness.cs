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
    private readonly ConcurrentQueue<string> _proxyAuth = new();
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
            return Results.Redirect("/target");
        });
        _app.MapPost("/unicode", async (HttpRequest http) =>
        {
            var message = JsonNode.Parse(await new StreamReader(http.Body).ReadToEndAsync())!;
            return Results.Text($"{{\"jsonrpc\":\"2.0\",\"id\":{message["id"]},\"result\":{{\"text\":\"h\u00e9llo \u2713\"}}}}", "application/json; charset=utf-8");
        });
        _app.Map("/target", () =>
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

    public IReadOnlyCollection<string> ProxyAuthorizations => _proxyAuth;

    // When set, the proxy accepts a CONNECT and never answers it.
    public bool ProxySilent { get; set; }

    public RelayProcess Launch(
        string script, IReadOnlyList<string> toolDirs, IReadOnlyDictionary<string, string> env, TimeSpan? bound = null)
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

        return RelayProcess.Spawn(start, bound ?? TimeSpan.FromSeconds(60));
    }

    public async Task<IReadOnlyList<string>> RunAsync(
        string script, IReadOnlyList<string> toolDirs, IReadOnlyList<string> requests, IReadOnlyDictionary<string, string> env)
    {
        await using var process = Launch(script, toolDirs, env);
        foreach (var request in requests)
        {
            await process.WriteLineAsync(request);
        }

        process.CloseInput();
        var lines = new List<string>();
        while (await process.ReadLineAsync() is { } line)
        {
            lines.Add(line);
        }

        await process.WaitForExitAsync();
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
                var client = await _proxy!.AcceptTcpClientAsync();
                _ = Task.Run(() => TunnelAsync(client));
            }
            catch (Exception e) when (e is ObjectDisposedException or SocketException or InvalidOperationException)
            {
                return;
            }
        }
    }

    // A real CONNECT proxy: answers 200 and pipes the bytes both ways, so the bearer can be seen arriving through it.
    private async Task TunnelAsync(TcpClient client)
    {
        using var _ = client;
        try
        {
            var stream = client.GetStream();
            var head = new StringBuilder();
            var one = new byte[1];
            while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal) && await stream.ReadAsync(one) == 1)
            {
                head.Append((char)one[0]);
            }

            var lines = head.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            _connects.Enqueue(lines[0]);
            foreach (var line in lines.Where(l => l.StartsWith("Proxy-Authorization:", StringComparison.OrdinalIgnoreCase)))
            {
                _proxyAuth.Enqueue(line["Proxy-Authorization:".Length..].Trim());
            }

            if (ProxySilent)
            {
                while (await stream.ReadAsync(one) > 0)
                {
                    // Hold the connection open and say nothing until the relay gives up and closes it.
                }

                return;
            }

            var target = lines[0].Split(' ')[1].Split(':');
            using var upstream = new TcpClient();
            await upstream.ConnectAsync(target[0], int.Parse(target[1], System.Globalization.CultureInfo.InvariantCulture));
            await stream.WriteAsync("HTTP/1.1 200 Connection Established\r\n\r\n"u8.ToArray());
            var up = upstream.GetStream();
            await Task.WhenAny(stream.CopyToAsync(up), up.CopyToAsync(stream));
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException)
        {
            // The relay closed its side: the tunnel is over.
        }
    }
}

// A relay process: kills itself when disposed, drains stderr so a chatty relay cannot fill the pipe, and bounds every read.
internal sealed class RelayProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly DateTimeOffset _deadline;
    private readonly Task _drain;

    private RelayProcess(Process process, TimeSpan bound)
    {
        _process = process;
        _deadline = TimeProvider.System.GetUtcNow() + bound;
        _drain = Task.Run(async () =>
        {
            var chunk = new char[4096];
            while (await process.StandardError.ReadAsync(chunk.AsMemory()) > 0)
            {
                // Discard it: only the pipe has to keep emptying.
            }
        });
        Id = process.Id;
    }

    public int Id { get; }

    private TimeSpan Left => TimeSpan.FromTicks(Math.Max(0, (_deadline - TimeProvider.System.GetUtcNow()).Ticks));

    public static RelayProcess Spawn(ProcessStartInfo start, TimeSpan bound) => new(Process.Start(start)!, bound);

    public Task WriteLineAsync(string line) => _process.StandardInput.WriteLineAsync(line);

    public void CloseInput() => _process.StandardInput.Close();

    public async Task<string?> ReadLineAsync()
    {
        using var bound = new CancellationTokenSource(Left);
        return await _process.StandardOutput.ReadLineAsync(bound.Token);
    }

    public async Task WaitForExitAsync()
    {
        using var bound = new CancellationTokenSource(Left);
        await _process.WaitForExitAsync(bound.Token);
    }

    public async Task<bool> SignalAsync(string signal)
    {
        using var kill = Process.Start(new ProcessStartInfo("kill", [$"-{signal}", Id.ToString(System.Globalization.CultureInfo.InvariantCulture)]));
        await kill!.WaitForExitAsync();
        return kill.ExitCode == 0;
    }

    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }

        // Bounded, so a process that will not die fails the test in seconds instead of passing after it ends on its own.
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await _process.WaitForExitAsync(bound.Token);
        if (await Task.WhenAny(_drain, Task.Delay(Timeout.Infinite, bound.Token)) != _drain)
        {
            throw new TimeoutException("The relay's stderr did not close.");
        }

        _process.Dispose();
    }
}

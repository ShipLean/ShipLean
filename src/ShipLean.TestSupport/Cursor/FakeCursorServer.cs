using System.Collections.Concurrent;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ShipLean.TestSupport.Cursor;

// Cursor's API on a real loopback socket (Kestrel, port 0): http://127.0.0.1:<port> is the ApiOrigin to give a CursorCall. It serves the
// routes of CursorWire with its canned bodies, records every request (path, query, headers, body), and answers a different status and body
// for a route after Answer. Dispose it at teardown.
public sealed class FakeCursorServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentQueue<ReceivedCursorRequest> _received = new();
    private readonly ConcurrentDictionary<string, CannedAnswer> _answers = new();

    private FakeCursorServer(WebApplication app, string url)
    {
        _app = app;
        Url = url;
    }

    public string Url { get; }

    public IReadOnlyList<ReceivedCursorRequest> Received => [.. _received];

    public static async Task<FakeCursorServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        FakeCursorServer? server = null;
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            var headers = context.Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);
            var path = context.Request.Path.Value ?? "/";
            var route = RouteOf(context.Request.Method, path);
            server!._received.Enqueue(new ReceivedCursorRequest(context.Request.Method, path, string.Join("&", context.Request.Query.Select(q => $"{q.Key}={q.Value}")), headers, body, route));
            var answer = server._answers.TryGetValue(route, out var scripted) ? scripted : Canned(route);
            context.Response.StatusCode = answer.Status;
            context.Response.ContentType = answer.ContentType;
            await context.Response.WriteAsync(answer.Body);
        });
        await app.StartAsync();
        var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/');
        server = new FakeCursorServer(app, url);
        return server;
    }

    // What the next requests on a route (a CursorWire key) get: a status and a body, JSON unless contentType says otherwise.
    public void Answer(string route, int status, string body, string contentType = CursorWire.JsonType)
        => _answers[route] = new CannedAnswer(status, body, contentType);

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static string RouteOf(string method, string path)
    {
        var parts = path.Trim('/').Split('/');
        if (parts is ["v1", "sub-tokens"] or ["v1", "agents"] or ["v1", "models"])
        {
            return $"{method} {path}";
        }

        if (parts is ["v1", "agents", _, "archive" or "unarchive" or "runs" or "usage"])
        {
            return $"{method} /v1/agents/{{id}}/{parts[3]}";
        }

        if (parts is ["v1", "agents", _, "runs", _])
        {
            return $"{method} /v1/agents/{{id}}/runs/{{runId}}";
        }

        return parts is ["v1", "agents", _, "runs", _, "cancel" or "stream"]
            ? $"{method} /v1/agents/{{id}}/runs/{{runId}}/{parts[5]}"
            : $"{method} {path}";
    }

    private static CannedAnswer Canned(string route) => route switch
    {
        CursorWire.MintSubToken => new CannedAnswer(200, CursorWire.SubTokenBody, CursorWire.JsonType),
        CursorWire.CreateAgent => new CannedAnswer(201, CursorWire.AgentCreatedBody, CursorWire.JsonType),
        CursorWire.CreateRun => new CannedAnswer(201, CursorWire.RunCreatedBody, CursorWire.JsonType),
        CursorWire.CancelRun or CursorWire.Archive or CursorWire.Unarchive => new CannedAnswer(200, CursorWire.EmptyBody, CursorWire.JsonType),
        CursorWire.StreamRun => new CannedAnswer(200, CursorWire.StreamBody, CursorWire.SseType),
        CursorWire.GetRun => new CannedAnswer(200, CursorWire.RunBody, CursorWire.JsonType),
        CursorWire.GetUsage => new CannedAnswer(200, CursorWire.UsageBody, CursorWire.JsonType),
        CursorWire.ListModels => new CannedAnswer(200, CursorWire.ModelsBody, CursorWire.JsonType),
        _ => new CannedAnswer(404, CursorWire.ErrorBody, CursorWire.JsonType),
    };

    private sealed record CannedAnswer(int Status, string Body, string ContentType);

    public sealed record ReceivedCursorRequest(string Method, string Path, string Query, IReadOnlyDictionary<string, string> Headers, string Body, string Route)
    {
        public string? Bearer => Headers.TryGetValue("Authorization", out var value) && value.StartsWith("Bearer ", StringComparison.Ordinal) ? value["Bearer ".Length..] : null;
    }
}

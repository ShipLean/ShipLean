using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Cursor's Cloud Agents API over the named HttpClient `cursor-api`. Every non-2xx answer, an unreachable server, a timeout and an answer
// that cannot be read throw CursorApiException, classified by ICursorRefusals; the exception's message leaves the body out and its Body
// is scrubbed. A run's stream is read with ResponseHeadersRead and resumes from Last-Event-ID, after a short wait, when the connection drops,
// goes 90 seconds without bytes, or closes while the run is still going; consecutive failures are bounded and any event resets the count.
// A stream that closes cleanly asks for the run once: a terminal status (FINISHED, ERROR, CANCELLED) is yielded and ends it.
public sealed class CursorAgentsHttpApi(IHttpClientFactory clients, ICursorRefusals refusals, TimeProvider time) : ICursorAgentsApi
{
    public const int MaxReconnects = 3;

    public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(90);
    public static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(1);

    private const string StatusKind = "status";
    private const int MaxErrorBodyChars = 65536;
    private const string UnreadableText = "Cursor's answer could not be read.";

    private static readonly HashSet<string> TerminalStatuses = new(["FINISHED", "ERROR", "CANCELLED"], StringComparer.Ordinal);

    public async Task<CursorSubToken> MintSubTokenAsync(CursorCall call, string email, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Post, "/v1/sub-tokens", CursorJson.SubTokenRequest(email), CursorJson.ReadSubToken, ct);

    public async Task<CursorAgentCreated> CreateAgentAsync(CursorCall call, CursorAgentCreate create, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Post, "/v1/agents", CursorJson.AgentCreateRequest(create), CursorJson.ReadAgentCreated, ct);

    public async Task<CursorRunCreated> CreateRunAsync(CursorCall call, string agentId, CursorRunCreate create, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Post, $"/v1/agents/{Escape(agentId)}/runs", CursorJson.RunCreateRequest(create), CursorJson.ReadRunCreated, ct);

    public async Task CancelRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Post, $"/v1/agents/{Escape(agentId)}/runs/{Escape(runId)}/cancel", "{}", _ => true, ct);

    public async Task ArchiveAsync(CursorCall call, string agentId, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Post, $"/v1/agents/{Escape(agentId)}/archive", "{}", _ => true, ct);

    public async Task UnarchiveAsync(CursorCall call, string agentId, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Post, $"/v1/agents/{Escape(agentId)}/unarchive", "{}", _ => true, ct);

    public async Task<CursorRun> GetRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Get, $"/v1/agents/{Escape(agentId)}/runs/{Escape(runId)}", null, CursorJson.ReadRun, ct);

    public async Task<CursorUsage> GetUsageAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Get, $"/v1/agents/{Escape(agentId)}/usage?runId={Escape(runId)}", null, CursorJson.ReadUsage, ct);

    public async Task<IReadOnlyList<CursorModel>> ListModelsAsync(CursorCall call, CancellationToken ct = default)
        => await SendAsync(call, HttpMethod.Get, "/v1/models", null, CursorJson.ReadModels, ct);

    public async IAsyncEnumerable<CursorRunEvent> StreamRunAsync(CursorCall call, string agentId, string runId, [EnumeratorCancellation] CancellationToken ct = default)
    {
        var path = $"/v1/agents/{Escape(agentId)}/runs/{Escape(runId)}/stream";
        string? lastId = null;
        var drops = 0;
        while (true)
        {
            if (drops > 0)
            {
                await Task.Delay(ReconnectDelay, time, ct);
            }

            using var response = await OpenStreamAsync(call, path, lastId, ct);
            using var idle = new CancellationTokenSource(IdleTimeout, time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, idle.Token);
            await using var body = await ReadStreamAsync(response, ct);
            idle.CancelAfter(IdleTimeout);
            await using var messages = CursorSse.ReadAsync(body, () => idle.CancelAfter(IdleTimeout), linked.Token).GetAsyncEnumerator(linked.Token);
            var terminal = false;
            var dropped = false;
            while (!terminal)
            {
                SseMessage message;
                try
                {
                    if (!await messages.MoveNextAsync())
                    {
                        break;
                    }

                    message = messages.Current;
                }
                catch (Exception lost) when (!ct.IsCancellationRequested && lost is IOException or HttpRequestException or OperationCanceledException)
                {
                    dropped = true;
                    break;
                }

                drops = 0;
                lastId = message.Id ?? lastId;
                var runEvent = ReadEvent(message);
                terminal = runEvent is { Kind: StatusKind, Status: { } status } && TerminalStatuses.Contains(status);
                yield return runEvent;
            }

            if (terminal)
            {
                yield break;
            }

            if (!dropped)
            {
                var run = await GetRunAsync(call, agentId, runId, ct);
                if (TerminalStatuses.Contains(run.Status))
                {
                    yield return new CursorRunEvent(StatusKind, null, run.Status);
                    yield break;
                }
            }

            drops++;
            if (drops > MaxReconnects)
            {
                throw Refused(null, string.Empty, "The Cursor stream kept closing before the run ended.");
            }
        }
    }

    private async Task<Stream> ReadStreamAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadAsStreamAsync(ct);
        }
        catch (IOException)
        {
            throw Refused(null, string.Empty);
        }
    }

    private async Task<HttpResponseMessage> OpenStreamAsync(CursorCall call, string path, string? lastId, CancellationToken ct)
    {
        using var request = NewRequest(call, HttpMethod.Get, path, null);
        request.Headers.Accept.ParseAdd("text/event-stream");
        if (lastId is not null)
        {
            request.Headers.TryAddWithoutValidation("Last-Event-ID", lastId);
        }

        return await SendRawAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    private async Task<T> SendAsync<T>(CursorCall call, HttpMethod method, string path, string? json, Func<string, T> read, CancellationToken ct)
    {
        using var request = NewRequest(call, method, path, json);
        using var response = await SendRawAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        string text;
        try
        {
            text = await response.Content.ReadAsStringAsync(ct);
        }
        catch (IOException)
        {
            throw Refused(null, string.Empty);
        }

        try
        {
            return read(text);
        }
        catch (Exception unreadable) when (unreadable is JsonException or FormatException or InvalidOperationException)
        {
            throw Refused((int)response.StatusCode, string.Empty, UnreadableText);
        }
    }

    // A successful response, or the CursorApiException for a non-2xx answer, an unreachable server or a timeout.
    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, HttpCompletionOption completion, CancellationToken ct)
    {
        var client = clients.CreateClient(CursorApiServices.HttpClientName);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, completion, ct);
        }
        catch (HttpRequestException)
        {
            throw Refused(null, string.Empty);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw Refused(null, string.Empty);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            throw Refused(status, await ReadErrorBodyAsync(response, status, ct));
        }
    }

    // At most MaxErrorBodyChars of the body: an error answer is never worth more.
    private async Task<string> ReadErrorBodyAsync(HttpResponseMessage response, int status, CancellationToken ct)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var buffer = new char[MaxErrorBodyChars];
            var count = await reader.ReadBlockAsync(buffer, ct);
            return new string(buffer, 0, count);
        }
        catch (IOException)
        {
            throw Refused(status, string.Empty);
        }
    }

    private CursorApiException Refused(int? status, string body, string? message = null)
        => new(status, AgentErrorText.Scrub(body) ?? string.Empty, refusals.Classify(status, body), message);

    private CursorRunEvent ReadEvent(SseMessage message)
    {
        try
        {
            return CursorJson.ReadRunEvent(message);
        }
        catch (Exception unreadable) when (unreadable is JsonException or FormatException or InvalidOperationException)
        {
            throw Refused(null, string.Empty, UnreadableText);
        }
    }

    private static HttpRequestMessage NewRequest(CursorCall call, HttpMethod method, string path, string? json)
    {
        var request = new HttpRequestMessage(method, new Uri($"{call.ApiOrigin.TrimEnd('/')}{path}", UriKind.Absolute));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", call.BearerToken);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        return request;
    }

    private static string Escape(string segment) => Uri.EscapeDataString(segment);
}

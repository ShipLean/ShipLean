using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Cursor's Cloud Agents API over the named HttpClient `cursor-api`. Every non-2xx answer, an unreachable server, a timeout and an answer
// that cannot be read throw CursorApiException, classified by ICursorRefusals; the exception's message leaves the body out and its Body
// is scrubbed. A run's stream is read with ResponseHeadersRead, resumes from Last-Event-ID after a dropped connection (a bounded number of
// times) and, when it ends without a terminal status event, asks for the run once and yields its status.
public sealed class CursorAgentsHttpApi(IHttpClientFactory clients, ICursorRefusals refusals) : ICursorAgentsApi
{
    public const int MaxReconnects = 3;

    private const string Running = "RUNNING";
    private const string StatusKind = "status";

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
        var reconnects = 0;
        while (true)
        {
            using var response = await OpenStreamAsync(call, path, lastId, ct);
            var terminal = false;
            var dropped = false;
            await using var body = await response.Content.ReadAsStreamAsync(ct);
            var messages = CursorSse.ReadAsync(body, ct).GetAsyncEnumerator(ct);
            await using (messages)
            {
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
                    catch (IOException) when (!ct.IsCancellationRequested)
                    {
                        dropped = true;
                        break;
                    }
                    catch (HttpRequestException) when (!ct.IsCancellationRequested)
                    {
                        dropped = true;
                        break;
                    }

                    lastId = message.Id ?? lastId;
                    var runEvent = ReadEvent(message);
                    terminal = runEvent is { Kind: StatusKind, Status: not null and not Running };
                    yield return runEvent;
                }
            }

            if (terminal)
            {
                yield break;
            }

            if (dropped)
            {
                reconnects++;
                if (reconnects > MaxReconnects)
                {
                    throw Refused(null, string.Empty);
                }

                continue;
            }

            var run = await GetRunAsync(call, agentId, runId, ct);
            yield return new CursorRunEvent(StatusKind, null, run.Status);
            yield break;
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
        var text = await response.Content.ReadAsStringAsync(ct);
        try
        {
            return read(text);
        }
        catch (Exception unreadable) when (unreadable is JsonException or FormatException or InvalidOperationException)
        {
            throw Refused((int)response.StatusCode, string.Empty);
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
            var body = await response.Content.ReadAsStringAsync(ct);
            throw Refused((int)response.StatusCode, body);
        }
    }

    private CursorApiException Refused(int? status, string body)
        => new(status, AgentErrorText.Scrub(body) ?? string.Empty, refusals.Classify(status, body));

    private CursorRunEvent ReadEvent(SseMessage message)
    {
        try
        {
            return CursorJson.ReadRunEvent(message);
        }
        catch (Exception unreadable) when (unreadable is JsonException or FormatException or InvalidOperationException)
        {
            throw Refused(null, string.Empty);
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

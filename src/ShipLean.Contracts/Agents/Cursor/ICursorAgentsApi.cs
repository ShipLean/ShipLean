namespace ShipLean.Contracts.Agents.Cursor;

// Cursor's Cloud Agents API, one method per call the transport makes. A non-2xx answer throws CursorApiException.
public interface ICursorAgentsApi
{
    // POST /v1/sub-tokens {"forUserEmail"}: a token that acts as that team member.
    Task<CursorSubToken> MintSubTokenAsync(CursorCall call, string email, CancellationToken ct = default);

    // POST /v1/agents: a 409 means the agent already exists (Kind Duplicate).
    Task<CursorAgentCreated> CreateAgentAsync(CursorCall call, CursorAgentCreate create, CancellationToken ct = default);

    // POST /v1/agents/{id}/runs
    Task<CursorRunCreated> CreateRunAsync(CursorCall call, string agentId, CursorRunCreate create, CancellationToken ct = default);

    // POST /v1/agents/{id}/runs/{runId}/cancel
    Task CancelRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default);

    // POST /v1/agents/{id}/archive and /unarchive
    Task ArchiveAsync(CursorCall call, string agentId, CancellationToken ct = default);

    Task UnarchiveAsync(CursorCall call, string agentId, CancellationToken ct = default);

    // GET /v1/agents/{id}/runs/{runId}/stream (SSE); ends when the run does.
    IAsyncEnumerable<CursorRunEvent> StreamRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default);

    // GET /v1/agents/{id}/runs/{runId}
    Task<CursorRun> GetRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default);

    // GET /v1/agents/{id}/usage?runId=
    Task<CursorUsage> GetUsageAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default);

    // GET /v1/models
    Task<IReadOnlyList<CursorModel>> ListModelsAsync(CursorCall call, CancellationToken ct = default);
}

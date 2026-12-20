using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// TODO: every call goes over the named HttpClient `cursor-api` once the Cursor HTTP client task writes it; until then each one is not configured.
public sealed class CursorAgentsHttpApi : ICursorAgentsApi
{
    private const string NotConfiguredText = "The Cursor client is not built yet.";

    public Task<CursorSubToken> MintSubTokenAsync(CursorCall call, string email, CancellationToken ct = default)
        => Task.FromException<CursorSubToken>(ApiException.NotConfigured(NotConfiguredText));

    public Task<CursorAgentCreated> CreateAgentAsync(CursorCall call, CursorAgentCreate create, CancellationToken ct = default)
        => Task.FromException<CursorAgentCreated>(ApiException.NotConfigured(NotConfiguredText));

    public Task<CursorRunCreated> CreateRunAsync(CursorCall call, string agentId, CursorRunCreate create, CancellationToken ct = default)
        => Task.FromException<CursorRunCreated>(ApiException.NotConfigured(NotConfiguredText));

    public Task CancelRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => Task.FromException(ApiException.NotConfigured(NotConfiguredText));

    public Task ArchiveAsync(CursorCall call, string agentId, CancellationToken ct = default)
        => Task.FromException(ApiException.NotConfigured(NotConfiguredText));

    public Task UnarchiveAsync(CursorCall call, string agentId, CancellationToken ct = default)
        => Task.FromException(ApiException.NotConfigured(NotConfiguredText));

    public IAsyncEnumerable<CursorRunEvent> StreamRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => throw ApiException.NotConfigured(NotConfiguredText);

    public Task<CursorRun> GetRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => Task.FromException<CursorRun>(ApiException.NotConfigured(NotConfiguredText));

    public Task<CursorUsage> GetUsageAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => Task.FromException<CursorUsage>(ApiException.NotConfigured(NotConfiguredText));

    public Task<IReadOnlyList<CursorModel>> ListModelsAsync(CursorCall call, CancellationToken ct = default)
        => Task.FromException<IReadOnlyList<CursorModel>>(ApiException.NotConfigured(NotConfiguredText));
}

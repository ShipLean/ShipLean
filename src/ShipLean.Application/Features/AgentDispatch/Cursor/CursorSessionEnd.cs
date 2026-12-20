using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// The ends of a Cursor agent's life that must be safe to repeat: an end hook can run twice for one session (stale, then the real end), and Stop can
// cancel a run that already finished. Cursor answering 404 (the agent or run is gone) or 409 (already archived or finished) means the work is done.
internal static class CursorSessionEnd
{
    public static Task ArchiveAsync(ICursorAgentsApi api, CursorCall call, string agentId, CancellationToken ct)
        => TolerateAlreadyDoneAsync(() => api.ArchiveAsync(call, agentId, ct));

    public static Task CancelRunAsync(ICursorAgentsApi api, CursorCall call, string agentId, string runId, CancellationToken ct)
        => TolerateAlreadyDoneAsync(() => api.CancelRunAsync(call, agentId, runId, ct));

    public static Task UnarchiveAsync(ICursorAgentsApi api, CursorCall call, string agentId, CancellationToken ct)
        => TolerateAlreadyDoneAsync(() => api.UnarchiveAsync(call, agentId, ct));

    private static async Task TolerateAlreadyDoneAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (CursorApiException refused) when (refused.Status is 404 or 409)
        {
            return;
        }
    }

    // Text safe to store, show and log: Cursor's own words with the connection's key and the bearer taken out first (they can be short enough for the
    // general scrubber to miss), then scrubbed.
    public static string SafeText(string text, params string?[] secrets)
    {
        foreach (var secret in secrets.Where(s => !string.IsNullOrEmpty(s)))
        {
            text = text.Replace(secret!, "[redacted]", StringComparison.Ordinal);
        }

        return AgentErrorText.Scrub(text) ?? string.Empty;
    }
}

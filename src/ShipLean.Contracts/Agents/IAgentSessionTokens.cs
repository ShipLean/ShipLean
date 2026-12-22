namespace ShipLean.Contracts.Agents;

// The tokens a cursor-cloud agent calls ShipLean's MCP endpoint with (shl_as_..., 32 random bytes). Only the SHA-256 is stored, so the
// plaintext exists once, in the value IssueAsync returns.
public interface IAgentSessionTokens
{
    // A new token for the session. Several may be live at once.
    Task<string> IssueAsync(Guid sessionId, CancellationToken ct = default);

    // The identity behind the token, or null when it is unknown or its session is not live (submitted, working or inputRequired).
    Task<AgentSessionTokenIdentity?> FindLiveAsync(string token, CancellationToken ct = default);

    // Sets agent_contacted_at the first time only.
    Task MarkContactedAsync(Guid sessionId, CancellationToken ct = default);
}

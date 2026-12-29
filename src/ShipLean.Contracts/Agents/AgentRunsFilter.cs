namespace ShipLean.Contracts.Agents;

// The runs list's query string. Every word of Words has to match; Mode and State are the agent_session values; Before is the id of the
// last run already shown.
public sealed record AgentRunsFilter(string? Words = null, Guid? ConnectionId = null, string? Mode = null, string? State = null, Guid? Before = null);

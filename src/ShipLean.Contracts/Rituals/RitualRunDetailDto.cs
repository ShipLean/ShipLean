using ShipLean.Contracts.Agents;

namespace ShipLean.Contracts.Rituals;

// GET .../runs/{runId}. Question is the agent's open question while the run waits for an answer. Session is null for a skipped or blocked run.
public sealed record RitualRunDetailDto(RitualRunDto Run, string? Question, string? ClosingMessage, string? NextDueLabel, string ActsAsName, AgentSessionDto? Session);

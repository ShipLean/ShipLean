namespace ShipLean.Contracts.Agents;

// What a Cursor run used, as the run watcher stored it on the session when the run ended (agent_session.usage). CostUsd is null when
// Cursor does not report a cost. The session read carries it; Inspection's Cost view does not (it reads telemetry).
public sealed record AgentUsageDto(long InputTokens, long OutputTokens, decimal? CostUsd);

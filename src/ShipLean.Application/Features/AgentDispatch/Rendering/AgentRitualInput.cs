namespace ShipLean.Application.Features.AgentDispatch.Rendering;

// The ritual run a ritual session belongs to, as the agent is told it. ScheduledFor is null for Run now. Url opens the run.
public sealed record AgentRitualInput(string Id, string Name, string ProjectKey, string RunId, DateTimeOffset? ScheduledFor, string Url);

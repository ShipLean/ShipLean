namespace ShipLean.Application.Features.AgentDispatch.Rendering;

// What AgentContextLoader.LoadRitualAsync needs to build a ritual session's input: the session's own columns, the ritual and its run.
// ScheduledFor is null for Run now. Guidance is the ritual's prompt on `created` and null on `prompted`.
internal sealed record AgentRitualFacts(
    Guid SessionId, DateTimeOffset CreatedAt, Guid ConnectionId, Guid CreatorId, Guid ProjectId, Guid RitualId, string Name, Guid RunId,
    DateTimeOffset? ScheduledFor, string RepoUrl, string BaseBranch, string? Guidance);

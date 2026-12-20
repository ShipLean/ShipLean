namespace ShipLean.Contracts.Agents;

// What a ritual's session starts with: the ritual and the run it belongs to, the prompt, who it acts as and where the agent works.
// ScheduledFor is null for Run now.
public sealed record RitualSessionStart(
    Guid RitualId, Guid RunId, Guid ProjectId, string Name, string Prompt, DateTimeOffset? ScheduledFor, Guid ActsAs, Guid ConnectionId, string RepoUrl, string BaseBranch);

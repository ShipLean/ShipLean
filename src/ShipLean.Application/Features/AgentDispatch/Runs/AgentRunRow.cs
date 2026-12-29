namespace ShipLean.Application.Features.AgentDispatch.Runs;

internal sealed record AgentRunRow(
    Guid Id, string Mode, string State, string ConnectionName, string ProjectKey, string? Role, string Title, string? ItemKey, string? DesignName,
    Guid? RitualId, Guid? RitualRunId, string StartedByName, DateTimeOffset StartedAt, DateTimeOffset LastActivityAt, DateTimeOffset? EndedAt,
    string? EndReason, string? EndDetail);

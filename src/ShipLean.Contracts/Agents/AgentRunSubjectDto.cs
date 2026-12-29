namespace ShipLean.Contracts.Agents;

// What a run is about. A ritual's run has RitualId and RitualRunId and no ItemKey; every other run has the ItemKey of its work item.
// DesignName is the design's file name, for a design run.
public sealed record AgentRunSubjectDto(string Title, string? ItemKey, string? DesignName, Guid? RitualId, Guid? RitualRunId);

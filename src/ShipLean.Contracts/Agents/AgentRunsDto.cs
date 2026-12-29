namespace ShipLean.Contracts.Agents;

// Newest first, 50 at a time. Total counts every run the filter matches. NextBefore goes back as `before`; null on the last page.
public sealed record AgentRunsDto(IReadOnlyList<AgentRunDto> Runs, int Total, Guid? NextBefore);

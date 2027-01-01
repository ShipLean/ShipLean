namespace ShipLean.Contracts.Findings;

public sealed record FindingsViewAgentsDto(string TotalLabel, IReadOnlyList<FindingsViewAgentDto> Rows);

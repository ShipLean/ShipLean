namespace ShipLean.Contracts.Findings;

// One agent's tool calls. BarPercent is against the largest row.
public sealed record FindingsViewAgentDto(string Name, string Label, double BarPercent);

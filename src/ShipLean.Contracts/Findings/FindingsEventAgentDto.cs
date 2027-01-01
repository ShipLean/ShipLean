namespace ShipLean.Contracts.Findings;

// What the .NET library knows about the MCP client that made a call (K1).
public sealed record FindingsEventAgentDto(string? ClientInfo, string? Originator, string? UserAgent);

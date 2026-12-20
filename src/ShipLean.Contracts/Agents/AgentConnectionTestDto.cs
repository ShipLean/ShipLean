namespace ShipLean.Contracts.Agents;

// Test connection's result: Reached is true for any HTTP answer, and HttpStatus says which. Error is scrubbed, set when no
// answer came back. A cursor-cloud refusal is the exception: Reached is false with Cursor's status and a plain reason in Error.
public sealed record AgentConnectionTestDto(bool Reached, int? HttpStatus, string? Error, int DurationMs);

namespace ShipLean.Contracts.WorkItems.Estimates;

// The largest context an agent reached on a task, in thousands of tokens. Measured is false for a guess.
public sealed record ContextReport(int UsedK, int? StartK, bool Measured, int? Compactions);

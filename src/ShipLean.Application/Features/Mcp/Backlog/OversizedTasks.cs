namespace ShipLean.Application.Features.Mcp.Backlog;

// The Tasks listed, and how many there are in all.
public sealed record OversizedTasks(int Total, IReadOnlyList<OversizedTask> Listed);

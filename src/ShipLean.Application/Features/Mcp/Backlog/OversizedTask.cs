namespace ShipLean.Application.Features.Mcp.Backlog;

public sealed record OversizedTask(Guid Id, string Key, string Title, string State);

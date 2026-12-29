namespace ShipLean.Application.Features.AgentDispatch;

internal sealed record AgentRelatedRow(Guid Id, string Key, string Type, string Title, string Description, string? Goal);

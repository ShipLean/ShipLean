namespace ShipLean.Contracts.Automations;

// A row of a bulk write left out because its state is held. Message says who holds it; AgentName is that agent.
public sealed record LockedRowDto(Guid Id, string Key, string Message, string? AgentName);

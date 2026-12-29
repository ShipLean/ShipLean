namespace ShipLean.Contracts.Automations;

// A row of a bulk write left out because its state is held. Message says who holds it.
public sealed record LockedRowDto(Guid Id, string Key, string Message);

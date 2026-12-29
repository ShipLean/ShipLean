namespace ShipLean.Contracts.Automations;

// An item whose state is held now. Message is the sentence a person or an agent reads when a move is refused.
public sealed record HeldState(Guid WorkItemId, string Key, string AgentName, string Message);

namespace ShipLean.Contracts.Automations;

// The lock on an item whose state a board automation holds, as cards, rows and the item page draw it. Phase is starting, working,
// waiting or finishing. SinceLabel is the time ("14:02"), StartedLabel says the day too ("today 14:02") and MoveLabel is the move
// that started the agent ("New → Active"). SessionId is null until the agent's session exists.
public sealed record StateLockDto(
    string AgentName,
    string Phase,
    DateTimeOffset Since,
    string SinceLabel,
    string MoveLabel,
    string StartedLabel,
    Guid? SessionId);

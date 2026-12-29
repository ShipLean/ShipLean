namespace ShipLean.Application.Features.AgentDispatch.Automations;

// The closing block of an agent's final message. Name is the state it named (untrusted text); Body is the message without the block.
public sealed record ClosingState(ClosingStateKind Kind, string? Name, string Body);

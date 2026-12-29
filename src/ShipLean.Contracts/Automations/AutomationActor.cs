namespace ShipLean.Contracts.Automations;

// Who a write made by an automation acts for: the person who started the run, and the agent's name for the history.
public sealed record AutomationActor(Guid StartedBy, string AgentName);

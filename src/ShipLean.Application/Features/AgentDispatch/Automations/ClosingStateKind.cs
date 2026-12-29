namespace ShipLean.Application.Features.AgentDispatch.Automations;

// What the end of the agent's final message said (camelCase in automation_run.closing_kind).
public enum ClosingStateKind
{
    None,
    Named,
    Unreadable,
}

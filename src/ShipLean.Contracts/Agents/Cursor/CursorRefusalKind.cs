namespace ShipLean.Contracts.Agents.Cursor;

// Why Cursor refused a call. Auth: the key or sub-token is wrong. Duplicate: the agent id exists (a create counted as sent). Capacity: no
// worker or quota is free. Transient: worth one bounded retry. Other: a refusal that retrying will not change.
public enum CursorRefusalKind
{
    Auth,
    Duplicate,
    Capacity,
    Transient,
    Other,
}

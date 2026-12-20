namespace ShipLean.Contracts.Agents;

// The kinds of agent connection: ShipLean plays Linear's side of Linear's agent protocol, or launches agents on Cursor's Cloud Agents API.
public static class AgentConnectionTypes
{
    public const string LinearCompatible = "linear-compatible";
    public const string CursorCloud = "cursor-cloud";
}

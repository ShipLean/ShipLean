using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// agent_session.mode on the wire and in the table.
internal static class AgentSessionModes
{
    public const string Implement = "implement";
    public const string Propose = "propose";
    public const string Demo = "demo";
    public const string Design = "design";
    public const string Ritual = "ritual";

    public static string ToWire(AgentSessionMode mode) => mode switch
    {
        AgentSessionMode.Implement => Implement,
        AgentSessionMode.Propose => Propose,
        AgentSessionMode.Demo => Demo,
        AgentSessionMode.Design => Design,
        AgentSessionMode.Ritual => Ritual,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown agent session mode."),
    };
}

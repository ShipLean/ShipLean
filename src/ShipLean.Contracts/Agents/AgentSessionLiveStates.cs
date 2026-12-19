namespace ShipLean.Contracts.Agents;

// The agent_session.state values that hold a live-session slot (an item's one, ux_agent_session_live, or a design's one, ux_agent_session_live_design), as an SQL list for
// queries outside agent dispatch that must agree with the partial unique index.
public static class AgentSessionLiveStates
{
    public const string Sql = "('submitted', 'working', 'inputRequired')";
}

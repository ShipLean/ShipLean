namespace ShipLean.Contracts.Agents;

// What a person is told when an agent cannot start, for each AgentStartBlock.
public static class AgentStartMessages
{
    public static string For(AgentStartBlock block) => block switch
    {
        AgentStartBlock.NoConnection => "This project has no agent connection. Choose one in the project's General settings.",
        AgentStartBlock.NoRepository => "This project has no repository. Add its URL in the project's General settings.",
        AgentStartBlock.AtCapacity => "This agent connection is at its limit of running sessions for the project. Try again when one has finished.",
        _ => "An agent session is already running on this item.",
    };
}

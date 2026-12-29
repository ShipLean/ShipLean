using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// Every sentence a person or an agent reads about a state lock. All are plain text: state names and what the agent asked for
// go in as they are, and whoever shows them shows them as text.
public static class AutomationTexts
{
    // The name used when neither the session nor the run has a connection.
    public const string UnnamedAgent = "The agent";

    // The values of automation_run.chain_stopped.
    public const string ChainLimit = "limit";
    public const string ChainRepeat = "repeat";

    public static string RefusedMove(string key, string state, string agent, string since)
        => $"{key} stays in {state}: {agent} has been working on it since {since}. Stop the agent on the item's page to move it yourself.";

    public static AutomationResultDto Moved(string from, string to) => new(true, $"Next state: {to}. Moved from {from} to {to}.");

    public static AutomationResultDto NoneNamed(string state) => new(true, $"The agent named no next state. The item stayed in {state}.");

    public static AutomationResultDto Unreadable(string state) => new(false, $"The agent's next state could not be read. The item stayed in {state}.");

    public static AutomationResultDto UnknownState(string name, string type, string state)
        => new(false, $"The agent asked for “{name}”, which is not a state of this {type}. The item stayed in {state}.");

    public static AutomationResultDto SameState(string state) => new(true, $"The agent asked for {state}, where the item already was.");

    public static AutomationResultDto MoveRefused(string to, string state)
        => new(false, $"The agent asked for {to}, but the item could not be moved there. It stayed in {state}.");

    public static AutomationResultDto Closed(string to, string webhook) => new(true, $"Moved to {to}, because {webhook} was merged.");

    public static AutomationResultDto TooLate(string name) => new(false, $"The agent asked for “{name}” after the lock had ended. The item was not moved.");

    // Adds why the move started no further automation, which a person should look at; chainStopped is null when nothing stopped the chain.
    public static AutomationResultDto WithChain(AutomationResultDto result, string? chainStopped) => chainStopped switch
    {
        ChainLimit => result with { Ok = false, Text = $"{result.Text} No automation started: 3 had run in a row without a person." },
        ChainRepeat => result with { Ok = false, Text = $"{result.Text} No automation started: the same one had just run." },
        _ => result,
    };

    // block is null when the start was given up without a reason.
    public static string NotStarted(string to, AgentStartBlock? block)
    {
        var sentence = $"The move to {to} started no agent.";
        return block is { } reason ? $"{sentence} {AgentStartMessages.For(reason)}" : sentence;
    }

    public static string Stopping(string agent) => $"{agent} has not confirmed the stop yet. Until it does, a move starts no automation.";
}

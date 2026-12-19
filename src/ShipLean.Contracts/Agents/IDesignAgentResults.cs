namespace ShipLean.Contracts.Agents;

// What a design session's activities mean for the design's open batch (C5). AgentDispatch calls it after it commits an activity of a session in mode design, and the
// design review feature implements it; nothing else about the session crosses over.
public interface IDesignAgentResults
{
    // An elicitation ends the agent's turn: its reply block is applied, or a refusal block refuses the batch, or neither fails it. A response or an error ends the
    // session: a refusal block refuses the batch, otherwise it fails. Either way open pages are told the batch moved.
    Task ActivityAsync(Guid sessionId, string activityType, string body, CancellationToken cancellationToken);
}

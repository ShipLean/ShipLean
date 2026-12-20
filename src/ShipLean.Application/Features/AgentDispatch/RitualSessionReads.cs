using ShipLean.Contracts;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// A ritual's session as the Agent panel draws it, by the panel's own reader, so the activities, the labels and what a role may see of the end
// and the delivery attempts (AgentSessionVisibility) are the panel's. Who may read the session is the caller's check: this answers null
// only for an id that is not a ritual's session.
public sealed class RitualSessionReads(AgentPanelReader panel) : IRitualSessionReads
{
    public Task<AgentSessionDto?> ReadAsync(Guid sessionId, ProjectRole viewerRole, CancellationToken cancellationToken)
        => panel.RitualSessionAsync(sessionId, viewerRole, cancellationToken);
}

using ShipLean.Contracts;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// TODO: replaced by the ritual session reads, which read a ritual's session as the panel draws it.
public sealed class RitualSessionReads : IRitualSessionReads
{
    public Task<AgentSessionDto?> ReadAsync(Guid sessionId, ProjectRole viewerRole, CancellationToken cancellationToken)
        => throw new NotImplementedException("No route reaches the ritual session reads yet.");
}

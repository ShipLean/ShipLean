using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// TODO: starts, prompts and ends the design's agent session through the dispatcher; the design session lane replaces this.
// It has no session of its own: nothing is live, a send answers a new session id, and ending changes nothing.
public sealed class FakeDesignSessions : IDesignSessions
{
    public Task<DesignSessionLive?> LiveAsync(Guid featureId, string designName, CancellationToken cancellationToken)
        => Task.FromResult<DesignSessionLive?>(null);

    public Task<DesignSessionSent> SendAsync(Guid featureId, string designName, Guid senderId, string startText, string promptText, CancellationToken cancellationToken)
        => Task.FromResult(new DesignSessionSent(Guid.NewGuid(), true));

    public Task EndAsync(Guid featureId, string designName, Guid userId, CancellationToken cancellationToken)
        => Task.CompletedTask;
}

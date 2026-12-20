using System.Data.Common;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// TODO: replaced by the ritual sessions code, which inserts the session and its created delivery and answers reply and stop.
public sealed class RitualSessions : IRitualSessions
{
    public Task<Guid?> StartAsync(DbTransaction transaction, RitualSessionStart start, CancellationToken cancellationToken)
        => throw new NotImplementedException("No route reaches the ritual sessions yet.");

    public Task<bool> ReplyAsync(Guid sessionId, Guid userId, string text, CancellationToken cancellationToken)
        => throw new NotImplementedException("No route reaches the ritual sessions yet.");

    public Task<bool> StopAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
        => throw new NotImplementedException("No route reaches the ritual sessions yet.");
}

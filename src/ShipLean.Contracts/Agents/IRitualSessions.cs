using System.Data.Common;

namespace ShipLean.Contracts.Agents;

// A ritual's agent session: no work item, never a comment or a pull request link on an item. Every other rule of a session is unchanged.
public interface IRitualSessions
{
    // Inserts the session (mode ritual, submitted) and its `created` delivery on the caller's transaction. Null when the ritual already has a live session.
    Task<Guid?> StartAsync(DbTransaction transaction, RitualSessionStart start, CancellationToken cancellationToken);

    // False: the session is not waiting for an answer.
    Task<bool> ReplyAsync(Guid sessionId, Guid userId, string text, CancellationToken cancellationToken);

    // False: the session is not live.
    Task<bool> StopAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken);
}

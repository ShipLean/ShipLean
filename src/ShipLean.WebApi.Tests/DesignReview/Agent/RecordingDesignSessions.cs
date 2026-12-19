using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;

namespace ShipLean.WebApi.Tests.DesignReview.Agent;

// IDesignSessions as the batch tests need it: records every call, answers the session rows the test made (design_batch.agent_session_id is a real foreign key), and
// can be told the session died or that the start throws.
public sealed class RecordingDesignSessions : IDesignSessions
{
    private readonly Queue<Guid> _sessions = new();

    private readonly List<SentBatch> _sent = [];
    private readonly List<(Guid FeatureId, string DesignName)> _ended = [];

    public IReadOnlyList<SentBatch> Sent => _sent;

    public IReadOnlyList<(Guid FeatureId, string DesignName)> Ended => _ended;

    public void Reset()
    {
        _sent.Clear();
        _ended.Clear();
        _sessions.Clear();
        LiveSessionId = null;
        ThrowOnSend = false;
        OnLive = null;
        OnSend = null;
    }

    public Guid? LiveSessionId { get; set; }

    public bool ThrowOnSend { get; set; }

    // Runs after LiveAsync has decided its answer and before it returns it: the test moves the database on here, to drive an interleaving.
    public Func<Task>? OnLive { get; set; }

    // Runs inside SendAsync after the session started and before it returns: End or a settle landing while the hand-over is in flight.
    public Func<Task>? OnSend { get; set; }

    public void QueueSession(Guid sessionId) => _sessions.Enqueue(sessionId);

    public async Task<DesignSessionLive?> LiveAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        var live = LiveSessionId is { } id ? new DesignSessionLive(id, "inputRequired") : null;
        if (OnLive is { } hook)
        {
            OnLive = null;
            await hook();
        }

        return live;
    }

    public async Task<DesignSessionSent> SendAsync(Guid featureId, string designName, Guid senderId, string startText, string promptText, CancellationToken cancellationToken)
    {
        if (ThrowOnSend)
        {
            throw ApiException.Validation("No repository is set for this project.");
        }

        _sent.Add(new SentBatch(featureId, designName, senderId, startText, promptText));
        var started = LiveSessionId is null;
        var id = LiveSessionId ?? _sessions.Dequeue();
        LiveSessionId = id;
        if (OnSend is { } hook)
        {
            OnSend = null;
            await hook();
        }

        return new DesignSessionSent(id, started);
    }

    public Task EndAsync(Guid featureId, string designName, Guid userId, CancellationToken cancellationToken)
    {
        _ended.Add((featureId, designName));
        LiveSessionId = null;
        return Task.CompletedTask;
    }
}

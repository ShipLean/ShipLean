using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;

namespace ShipLean.WebApi.Tests.DesignReview.Agent;

public sealed record SentBatch(Guid FeatureId, string DesignName, Guid SenderId, string StartText, string PromptText);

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
        LiveSessionId = null;
        ThrowOnSend = false;
    }

    public Guid? LiveSessionId { get; set; }

    public bool ThrowOnSend { get; set; }

    public void QueueSession(Guid sessionId) => _sessions.Enqueue(sessionId);

    public Task<DesignSessionLive?> LiveAsync(Guid featureId, string designName, CancellationToken cancellationToken)
        => Task.FromResult(LiveSessionId is { } id ? new DesignSessionLive(id, "inputRequired") : null);

    public Task<DesignSessionSent> SendAsync(Guid featureId, string designName, Guid senderId, string startText, string promptText, CancellationToken cancellationToken)
    {
        if (ThrowOnSend)
        {
            throw ApiException.Validation("No repository is set for this project.");
        }

        _sent.Add(new SentBatch(featureId, designName, senderId, startText, promptText));
        var started = LiveSessionId is null;
        var id = LiveSessionId ?? _sessions.Dequeue();
        LiveSessionId = id;
        return Task.FromResult(new DesignSessionSent(id, started));
    }

    public Task EndAsync(Guid featureId, string designName, Guid userId, CancellationToken cancellationToken)
    {
        _ended.Add((featureId, designName));
        LiveSessionId = null;
        return Task.CompletedTask;
    }
}

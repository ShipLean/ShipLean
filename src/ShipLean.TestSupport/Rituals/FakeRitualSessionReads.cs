using ShipLean.Contracts;
using ShipLean.Contracts.Agents;

namespace ShipLean.TestSupport.Rituals;

// IRitualSessionReads for a test: records every call and answers with what the test sets. The default answer is no session.
public sealed class FakeRitualSessionReads : IRitualSessionReads
{
    private readonly List<RitualFakeCall> _calls = [];

    public IReadOnlyList<RitualFakeCall> Calls => _calls;

    public Func<Guid, ProjectRole, AgentSessionDto?> OnRead { get; set; } = (_, _) => null;

    public Task<AgentSessionDto?> ReadAsync(Guid sessionId, ProjectRole viewerRole, CancellationToken cancellationToken)
    {
        _calls.Add(new RitualFakeCall(nameof(ReadAsync), [sessionId, viewerRole]));
        return Task.FromResult(OnRead(sessionId, viewerRole));
    }
}

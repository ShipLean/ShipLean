using System.Data.Common;
using ShipLean.Contracts.Agents;

namespace ShipLean.TestSupport.Rituals;

// IRitualSessions for a test: records every call, writes nothing and answers with what the test sets. The defaults: StartAsync answers a
// new session id, ReplyAsync and StopAsync answer true.
public sealed class FakeRitualSessions : IRitualSessions
{
    private readonly List<RitualFakeCall> _calls = [];

    public IReadOnlyList<RitualFakeCall> Calls => _calls;

    public Func<RitualSessionStart, Guid?> OnStart { get; set; } = _ => Guid.CreateVersion7();

    public Func<Guid, Guid, string, bool> OnReply { get; set; } = (_, _, _) => true;

    public Func<Guid, Guid, bool> OnStop { get; set; } = (_, _) => true;

    public Task<Guid?> StartAsync(DbTransaction transaction, RitualSessionStart start, CancellationToken cancellationToken)
    {
        _calls.Add(new RitualFakeCall(nameof(StartAsync), [start]));
        return Task.FromResult(OnStart(start));
    }

    public Task<bool> ReplyAsync(Guid sessionId, Guid userId, string text, CancellationToken cancellationToken)
    {
        _calls.Add(new RitualFakeCall(nameof(ReplyAsync), [sessionId, userId, text]));
        return Task.FromResult(OnReply(sessionId, userId, text));
    }

    public Task<bool> StopAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
    {
        _calls.Add(new RitualFakeCall(nameof(StopAsync), [sessionId, userId]));
        return Task.FromResult(OnStop(sessionId, userId));
    }
}

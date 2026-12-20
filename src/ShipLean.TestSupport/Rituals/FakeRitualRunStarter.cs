using System.Data.Common;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Contracts.Rituals;

namespace ShipLean.TestSupport.Rituals;

// IRitualRunStarter for a test: records every call, writes nothing and answers with what the test sets. The defaults: every start
// is Started with a new run and session, every missed record is a skipped run with reason Missed. ProjectId is what the answers carry.
public sealed class FakeRitualRunStarter : IRitualRunStarter
{
    private readonly List<RitualFakeCall> _calls = [];

    public IReadOnlyList<RitualFakeCall> Calls => _calls;

    public IReadOnlyList<RitualRunStarted> Published => [.. _calls.Where(c => c.Method == nameof(PublishAsync)).Select(c => (RitualRunStarted)c.Arguments[0]!)];

    public Guid ProjectId { get; set; } = Guid.Empty;

    public Func<RitualRunRequest, RitualRunStarted> OnStart { get; set; }

    public Func<RitualMissedRuns, RitualRunStarted> OnRecordMissed { get; set; }

    public FakeRitualRunStarter()
    {
        OnStart = request => new RitualRunStarted(
            ProjectId, request.RitualId, Guid.CreateVersion7(), request.Trigger, RitualRunOutcome.Started, null, Guid.CreateVersion7());
        OnRecordMissed = missed => new RitualRunStarted(
            ProjectId, missed.RitualId, Guid.CreateVersion7(), RitualRunTrigger.Schedule, RitualRunOutcome.Skipped, RitualRunReason.Missed, null);
    }

    public Task<RitualRunStarted> StartAsync(DbTransaction transaction, RitualRunRequest request, CancellationToken cancellationToken)
    {
        _calls.Add(new RitualFakeCall(nameof(StartAsync), [request]));
        return Task.FromResult(OnStart(request));
    }

    public Task<RitualRunStarted> RecordMissedAsync(DbTransaction transaction, RitualMissedRuns missed, CancellationToken cancellationToken)
    {
        _calls.Add(new RitualFakeCall(nameof(RecordMissedAsync), [missed]));
        return Task.FromResult(OnRecordMissed(missed));
    }

    public Task PublishAsync(RitualRunStarted started, CancellationToken cancellationToken)
    {
        _calls.Add(new RitualFakeCall(nameof(PublishAsync), [started]));
        return Task.CompletedTask;
    }
}

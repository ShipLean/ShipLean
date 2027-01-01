using System.Threading.RateLimiting;
using Npgsql;
using ShipLean.Application.Features.Findings.Intake;
using ShipLean.Contracts.Findings;

namespace ShipLean.Application.Features.Findings;

// From a batch to stored findings (K1 to K3). Anyone can send, so every rule is checked before the database is asked, and
// what a burst can take is bounded: the connections by a queue, each project's rows by a limit a minute. Both are counted
// in this process.
public sealed class FindingsIntake(NpgsqlDataSource dataSource, TimeProvider clock) : IFindingsIntake, IDisposable
{
    private const int StoredAtOnce = 4;
    private const int Waiting = 100;
    private const int EventsAMinute = 1000;
    private static readonly TimeSpan OldestEvent = TimeSpan.FromDays(30);

    private readonly FindingsStore _store = new(dataSource);

    private readonly ConcurrencyLimiter _queue = new(new ConcurrencyLimiterOptions
    {
        PermitLimit = StoredAtOnce, QueueLimit = Waiting, QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    });

    private readonly PartitionedRateLimiter<Guid> _projects = PartitionedRateLimiter.Create<Guid, Guid>(
        projectId => RateLimitPartition.GetFixedWindowLimiter(
            projectId, _ => new FixedWindowRateLimiterOptions { PermitLimit = EventsAMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    public async Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender sender, CancellationToken cancellationToken)
    {
        var checkedBatch = FindingsRules.Check(batch, sender);
        var now = clock.GetUtcNow();

        using var turn = await _queue.AcquireAsync(1, cancellationToken);
        if (!turn.IsAcquired)
        {
            return FindingsIntakeResult.TooMany;
        }

        if (await _store.FindProjectAsync(checkedBatch.App, cancellationToken) is not { } project)
        {
            return FindingsIntakeResult.UnknownApp;
        }

        using var events = _projects.AttemptAcquire(project.Id, checkedBatch.Events.Count);
        if (!events.IsAcquired)
        {
            return FindingsIntakeResult.TooMany;
        }

        var client = checkedBatch.Source == "web" ? FindingsClient.From(sender.UserAgent, sender.AcceptLanguage) : FindingsClient.None;
        DateTimeOffset[] times = [.. checkedBatch.Events.Select(e => now - Age(checkedBatch.Sent, e.At))];
        await _store.InsertAsync(project, checkedBatch, client, now, times, cancellationToken);
        return FindingsIntakeResult.Stored;
    }

    public void Dispose()
    {
        _queue.Dispose();
        _projects.Dispose();
    }

    // How long before it was sent the event happened, on the sender's clock, so that a wrong clock doesn't matter.
    private static TimeSpan Age(long sent, long at)
        => TimeSpan.FromTicks(Math.Clamp(TimeSpan.FromMilliseconds(sent - at).Ticks, 0, OldestEvent.Ticks));
}

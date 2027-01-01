using System.Collections.Concurrent;
using ShipLean.Contracts.Findings;

namespace ShipLean.WebApi.Tests.Findings;

// Stands in for the real intake where a test is about the controller: answers the result the batch's app name spells, else Stored.
internal sealed class AnsweringIntake : IFindingsIntake
{
    private readonly ConcurrentQueue<(FindingsBatchDto Batch, FindingsSender Sender)> _received = new();

    public IReadOnlyCollection<FindingsBatchDto> Batches => [.. _received.Select(r => r.Batch)];

    public IReadOnlyCollection<FindingsSender> Senders => [.. _received.Select(r => r.Sender)];

    public Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender sender, CancellationToken cancellationToken)
    {
        _received.Enqueue((batch, sender));
        return Task.FromResult(Enum.TryParse<FindingsIntakeResult>(batch.App, out var result) ? result : FindingsIntakeResult.Stored);
    }
}

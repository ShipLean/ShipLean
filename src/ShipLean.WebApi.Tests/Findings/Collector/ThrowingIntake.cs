using ShipLean.Contracts.Findings;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// An intake that fails as a broken database would, with a message that quotes what was sent.
internal sealed class ThrowingIntake : IFindingsIntake
{
    public Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender sender, CancellationToken cancellationToken)
        => throw new InvalidOperationException($"Could not store {batch.App}");
}

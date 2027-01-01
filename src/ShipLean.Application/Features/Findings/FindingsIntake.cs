using ShipLean.Contracts.Findings;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsIntake : IFindingsIntake
{
    // TODO: stores nothing and accepts any batch; replace with the checks of K1, the limits of K2 and the inserts of K3.
    public Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender sender, CancellationToken cancellationToken)
        => Task.FromResult(FindingsIntakeResult.Stored);
}

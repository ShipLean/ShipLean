namespace ShipLean.Contracts.Findings;

// Takes one batch from a library (K1, K2). A broken rule of K1 throws ApiException.Validation and stores nothing.
public interface IFindingsIntake
{
    Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender sender, CancellationToken cancellationToken);
}

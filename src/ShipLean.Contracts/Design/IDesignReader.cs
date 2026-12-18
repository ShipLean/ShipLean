namespace ShipLean.Contracts.Design;

public interface IDesignReader
{
    // Reads the project's repository now and saves the row. Nothing happens when another reader holds the lease. Never throws for a host failure.
    Task ReadAsync(Guid projectId, CancellationToken cancellationToken = default);
}

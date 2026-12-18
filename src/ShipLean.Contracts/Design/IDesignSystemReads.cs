namespace ShipLean.Contracts.Design;

// Callers check IProjectAccess first; both methods apply the Design gate.
public interface IDesignSystemReads
{
    Task<DesignSystemDto> GetAsync(Guid projectId, CancellationToken cancellationToken = default);

    // The README of the stored reading.
    Task<string?> ReadmeAsync(Guid projectId, CancellationToken cancellationToken = default);
}

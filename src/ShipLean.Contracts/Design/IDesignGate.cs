namespace ShipLean.Contracts.Design;

// The project's Design setting. Callers check IProjectAccess first, so a non-member gets not_found and never design_disabled.
public interface IDesignGate
{
    // Throws ApiException with code design_disabled when the project has Design off.
    Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);
}

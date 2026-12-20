namespace ShipLean.Contracts.Rituals;

// The project's Rituals setting. Callers check IProjectAccess first, so a non-member gets not_found and never rituals_disabled.
public interface IRitualsGate
{
    // Throws ApiException with code rituals_disabled when the project has Rituals off.
    Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);
}

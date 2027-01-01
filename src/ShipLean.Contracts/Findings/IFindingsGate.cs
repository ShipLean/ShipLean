namespace ShipLean.Contracts.Findings;

// The project's Findings setting. Callers check IProjectAccess first, so a non-member gets not_found and never findings_disabled.
public interface IFindingsGate
{
    // Throws ApiException with code findings_disabled when the project has Findings off.
    Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);
}

namespace ShipLean.Contracts.Sprints;

// The project's sprints setting. Callers check IProjectAccess first, so a non-member gets not_found and never sprints_disabled.
public interface ISprintsGate
{
    // Throws ApiException with code sprints_disabled when the project has sprints off.
    Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);
}

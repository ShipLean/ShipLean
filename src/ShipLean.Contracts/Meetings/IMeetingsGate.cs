namespace ShipLean.Contracts.Meetings;

// The project's Meetings setting. Callers check IProjectAccess first.
public interface IMeetingsGate
{
    // Throws ApiException with code meetings_disabled when the project has Meetings off.
    Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);
}

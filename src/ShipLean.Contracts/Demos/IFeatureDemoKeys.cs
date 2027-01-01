namespace ShipLean.Contracts.Demos;

// The Feature behind the demo routes' item key: project membership first, then not_found unless the key names a Feature of that project.
public interface IFeatureDemoKeys
{
    Task<Guid> RequireAsync(Guid projectId, string itemKey, CancellationToken cancellationToken = default);
}

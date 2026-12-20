namespace ShipLean.Contracts.Demos.Assets;

// Reads of a project's demo assets. The caller has checked the project access.
public interface IDemoAssets
{
    Task<DemoAssetsDto> ListAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DemoAssetFile>> FilesAsync(Guid projectId, DemoAssetKind? kind = null, CancellationToken cancellationToken = default);
}

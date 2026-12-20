namespace ShipLean.Contracts.Demos.Assets;

// The caller disposes the content.
public interface IDemoAssetFiles
{
    // The page: the current file.
    Task<DemoAssetContent> OpenAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default);

    // A link: 404 once replaced or removed.
    Task<DemoAssetContent> OpenExactAsync(Guid projectId, Guid attachmentId, CancellationToken cancellationToken = default);
}

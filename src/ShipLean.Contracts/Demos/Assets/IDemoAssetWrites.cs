using ShipLean.Contracts.Attachments;

namespace ShipLean.Contracts.Demos.Assets;

// The caller has checked the admin role.
public interface IDemoAssetWrites
{
    // Trims the fields and throws what a save would, without saving. assetId null: a new asset.
    Task<DemoAssetFields> CheckAsync(Guid projectId, Guid? assetId, DemoAssetFields fields, CancellationToken cancellationToken = default);

    Task<Guid> AddAsync(Guid projectId, DemoAssetFields fields, DemoAssetUpload file, AttachmentSource? source = null, CancellationToken cancellationToken = default);

    Task EditAsync(Guid projectId, Guid assetId, DemoAssetFields fields, DemoAssetUpload? file, AttachmentSource? source = null, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default);

    Task RestoreAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default);
}

using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Application.Features.Demos.Assets;

// TODO: a stand-in that changes nothing, until the store that saves, replaces, removes and restores assets takes its place.
public sealed class DemoAssetWrites : IDemoAssetWrites
{
    public Task<DemoAssetFields> CheckAsync(Guid projectId, Guid? assetId, DemoAssetFields fields, CancellationToken cancellationToken = default)
        => Task.FromResult(fields);

    public Task<Guid> AddAsync(Guid projectId, DemoAssetFields fields, DemoAssetUpload file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
        => Task.FromResult(Guid.NewGuid());

    public Task EditAsync(Guid projectId, Guid assetId, DemoAssetFields fields, DemoAssetUpload? file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RemoveAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RestoreAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

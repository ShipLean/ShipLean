using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Assets;

// TODO: a stand-in that finds no file, until the reader that opens an asset's current or exact file from the blob store takes its place.
public sealed class DemoAssetFiles : IDemoAssetFiles
{
    private const string NotFound = "That asset does not exist.";

    public Task<DemoAssetContent> OpenAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
        => throw ApiException.NotFound(NotFound);

    public Task<DemoAssetContent> OpenExactAsync(Guid projectId, Guid attachmentId, CancellationToken cancellationToken = default)
        => throw ApiException.NotFound(NotFound);
}

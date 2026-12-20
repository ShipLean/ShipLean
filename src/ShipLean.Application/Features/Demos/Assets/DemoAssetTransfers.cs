using Microsoft.AspNetCore.Http;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Assets;

// TODO: a stand-in whose links are all dead, until the service that checks a link's token and role, opens the file and takes the upload takes its place.
public sealed class DemoAssetTransfers : IDemoAssetTransfers
{
    public Task<DemoAssetContent> DownloadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default)
        => throw ApiException.NotFound("That download link is not valid.");

    public Task<DemoAssetUploadedDto> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default)
        => throw ApiException.NotFound("That upload link is not valid.");
}

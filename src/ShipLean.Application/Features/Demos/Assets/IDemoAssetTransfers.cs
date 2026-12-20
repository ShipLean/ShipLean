using Microsoft.AspNetCore.Http;
using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Application.Features.Demos.Assets;

// The anonymous link routes. A token that is not live, a lost role and a file that was removed or replaced all answer the same 404.
public interface IDemoAssetTransfers
{
    // GET api/downloads/demo-asset?token=: the caller disposes the content.
    Task<DemoAssetContent> DownloadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default);

    // PUT api/uploads/demo-asset?token=, the raw bytes.
    Task<DemoAssetUploadedDto> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default);
}

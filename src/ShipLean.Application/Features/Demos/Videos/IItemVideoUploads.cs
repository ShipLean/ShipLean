using Microsoft.AspNetCore.Http;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos;

// PUT api/uploads/video?token=: takes the request, as IDemoUploads does.
public interface IItemVideoUploads
{
    Task<ItemVideoUploadedDto> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default);

    // PUT api/uploads/video/thumbnail?token=: the thumbnail publish_video asked for, a PNG or JPEG.
    Task<ItemVideoUploadedDto> UploadThumbnailAsync(string token, HttpRequest request, CancellationToken cancellationToken = default);
}

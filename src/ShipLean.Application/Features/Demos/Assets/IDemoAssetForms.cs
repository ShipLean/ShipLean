using Microsoft.AspNetCore.Http;

namespace ShipLean.Application.Features.Demos.Assets;

// The page's multipart form: name, kind, whenToUse and source, then file last. It reads the form and saves through IDemoAssetWrites; the caller has checked the admin role.
public interface IDemoAssetForms
{
    Task AddAsync(Guid projectId, HttpRequest request, CancellationToken cancellationToken = default);

    // Without a file part the file stays.
    Task EditAsync(Guid projectId, Guid assetId, HttpRequest request, CancellationToken cancellationToken = default);
}

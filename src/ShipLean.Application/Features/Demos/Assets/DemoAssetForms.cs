using Microsoft.AspNetCore.Http;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Assets;

// The page's form: the fields are checked as soon as they are read, before any byte of the file is stored. A form that is refused is read to the end, up to the file limit.
public sealed class DemoAssetForms(IDemoAssetWrites writes, AttachmentLimits limits) : IDemoAssetForms
{
    public async Task AddAsync(Guid projectId, HttpRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var form = await DemoAssetFormReader.ReadAsync(request, limits.MaxBytes, cancellationToken);
            var fields = await writes.CheckAsync(projectId, null, form.Fields, cancellationToken);
            var upload = form.Upload() ?? throw ApiException.Validation("Choose a file to upload.", "file");
            await using (upload.Content)
            {
                await writes.AddAsync(projectId, fields, upload, null, cancellationToken);
            }
        }
        catch (ApiException)
        {
            await DemoAssetFormReader.DrainAsync(request, limits.MaxBytes, cancellationToken);
            throw;
        }
    }

    public async Task EditAsync(Guid projectId, Guid assetId, HttpRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var form = await DemoAssetFormReader.ReadAsync(request, limits.MaxBytes, cancellationToken);
            var fields = await writes.CheckAsync(projectId, assetId, form.Fields, cancellationToken);
            var upload = form.Upload();
            if (upload is null)
            {
                await writes.EditAsync(projectId, assetId, fields, null, null, cancellationToken);
                return;
            }

            await using (upload.Content)
            {
                await writes.EditAsync(projectId, assetId, fields, upload, null, cancellationToken);
            }
        }
        catch (ApiException)
        {
            await DemoAssetFormReader.DrainAsync(request, limits.MaxBytes, cancellationToken);
            throw;
        }
    }
}

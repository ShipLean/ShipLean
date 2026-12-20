using Microsoft.AspNetCore.Http;

namespace ShipLean.Application.Features.Demos.Assets;

// TODO: a stand-in that changes nothing, until the reader of the page's form, which saves through IDemoAssetWrites, takes its place.
public sealed class DemoAssetForms : IDemoAssetForms
{
    public Task AddAsync(Guid projectId, HttpRequest request, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task EditAsync(Guid projectId, Guid assetId, HttpRequest request, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

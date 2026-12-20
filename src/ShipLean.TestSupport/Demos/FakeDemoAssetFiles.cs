using System.Collections.Concurrent;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.TestSupport.Demos;

// IDemoAssetFiles over files a test adds: each open returns a new seekable stream of the same bytes, and any other asset or file is the same 404 the store gives.
public sealed class FakeDemoAssetFiles : IDemoAssetFiles
{
    private sealed record Held(Guid ProjectId, Guid AssetId, Guid AttachmentId, string FileName, string ContentType, byte[] Bytes, bool Inline);

    private readonly ConcurrentBag<Held> _held = [];

    public void Clear() => _held.Clear();

    // The asset's current file. A file that was replaced is added with the asset's id and a new attachment id: only the last one added is current.
    public void Add(Guid projectId, Guid assetId, Guid attachmentId, string fileName, string contentType, byte[] bytes, bool inline = false)
        => _held.Add(new Held(projectId, assetId, attachmentId, fileName, contentType, bytes, inline));

    public Task<DemoAssetContent> OpenAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
        => Task.FromResult(Opened(_held.Where(h => h.ProjectId == projectId && h.AssetId == assetId)));

    public Task<DemoAssetContent> OpenExactAsync(Guid projectId, Guid attachmentId, CancellationToken cancellationToken = default)
        => Task.FromResult(Opened(_held.Where(h => h.ProjectId == projectId && h.AttachmentId == attachmentId)));

    private static DemoAssetContent Opened(IEnumerable<Held> matches)
    {
        var held = matches.FirstOrDefault() ?? throw ApiException.NotFound("That asset does not exist.");
        return new DemoAssetContent(held.AttachmentId, held.FileName, held.ContentType, new MemoryStream(held.Bytes), held.Inline);
    }
}

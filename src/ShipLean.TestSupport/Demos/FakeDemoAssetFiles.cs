using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.TestSupport.Demos;

// IDemoAssetFiles over files a test adds, as contract C2 has it: an asset's last added file is its current one, a file that was replaced or removed is a 404 both
// ways, and so is another project's asset. Each open returns a new seekable stream of the same bytes. Safe to use from several threads.
public sealed class FakeDemoAssetFiles : IDemoAssetFiles
{
    private sealed record Held(Guid ProjectId, Guid AssetId, Guid AttachmentId, string FileName, string ContentType, byte[] Bytes, bool Inline);

    private readonly Lock _gate = new();

    private readonly List<Held> _held = [];

    public void Clear()
    {
        lock (_gate)
        {
            _held.Clear();
        }
    }

    // Adds an asset's file in the order given; a later file for the same asset replaces the earlier one, which then opens no more.
    public void Add(Guid projectId, Guid assetId, Guid attachmentId, string fileName, string contentType, byte[] bytes, bool inline = false)
    {
        lock (_gate)
        {
            _held.Add(new Held(projectId, assetId, attachmentId, fileName, contentType, bytes, inline));
        }
    }

    // Removes the asset: none of its files opens any more, by asset or by file.
    public void Remove(Guid projectId, Guid assetId)
    {
        lock (_gate)
        {
            _held.RemoveAll(h => h.ProjectId == projectId && h.AssetId == assetId);
        }
    }

    public Task<DemoAssetContent> OpenAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(Opened(Current(projectId, assetId)));
        }
    }

    public Task<DemoAssetContent> OpenExactAsync(Guid projectId, Guid attachmentId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var asked = _held.LastOrDefault(h => h.ProjectId == projectId && h.AttachmentId == attachmentId);
            var current = asked is null ? null : Current(projectId, asked.AssetId);
            return Task.FromResult(Opened(current is not null && current.AttachmentId == attachmentId ? current : null));
        }
    }

    private Held? Current(Guid projectId, Guid assetId) => _held.LastOrDefault(h => h.ProjectId == projectId && h.AssetId == assetId);

    private static DemoAssetContent Opened(Held? held)
    {
        var file = held ?? throw ApiException.NotFound("That asset does not exist.");
        return new DemoAssetContent(file.AttachmentId, file.FileName, file.ContentType, new MemoryStream(file.Bytes), file.Inline);
    }
}

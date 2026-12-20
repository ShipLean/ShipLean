using System.Collections.Concurrent;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.TestSupport.Demos;

// IDemoAssetWrites for tests of the callers: it records each call and saves nothing. Set Refusal and every call throws it, after being recorded.
public sealed class FakeDemoAssetWrites : IDemoAssetWrites
{
    private readonly ConcurrentQueue<DemoAssetWriteCall> _calls = new();

    public IReadOnlyList<DemoAssetWriteCall> Calls => [.. _calls];

    // What every call throws; null saves nothing and answers.
    public ApiException? Refusal { get; set; }

    // What AddAsync answers.
    public Guid AddedId { get; set; } = Guid.NewGuid();

    public void Clear()
    {
        _calls.Clear();
        Refusal = null;
    }

    public Task<DemoAssetFields> CheckAsync(Guid projectId, Guid? assetId, DemoAssetFields fields, CancellationToken cancellationToken = default)
        => Record("Check", projectId, assetId, fields, null, fields);

    public Task<Guid> AddAsync(Guid projectId, DemoAssetFields fields, DemoAssetUpload file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
        => Record("Add", projectId, null, fields, file.FileName, AddedId);

    public Task EditAsync(Guid projectId, Guid assetId, DemoAssetFields fields, DemoAssetUpload? file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
        => Record("Edit", projectId, assetId, fields, file?.FileName, true);

    public Task RemoveAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
        => Record("Remove", projectId, assetId, null, null, true);

    public Task RestoreAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
        => Record("Restore", projectId, assetId, null, null, true);

    private Task<T> Record<T>(string method, Guid projectId, Guid? assetId, DemoAssetFields? fields, string? fileName, T answer)
    {
        _calls.Enqueue(new DemoAssetWriteCall(method, projectId, assetId, fields, fileName));
        return Refusal is { } refusal ? throw refusal : Task.FromResult(answer);
    }
}

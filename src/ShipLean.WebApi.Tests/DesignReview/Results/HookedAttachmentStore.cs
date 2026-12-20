using System.Data.Common;
using ShipLean.Contracts.Attachments;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// What a test arms to run between an upload's pre-check and its commit: the hook runs just before the store stages the body, and may throw as a dropped connection would.
public sealed class StageHook
{
    public Func<Task>? BeforeStage { get; set; }

    // Runs just before CommitStagedAsync, and may throw as a full store or a dropped connection would.
    public Func<Task>? BeforeCommit { get; set; }

    // Runs just after CommitStagedAsync has committed, and may throw as a failed publish or an aborted request would.
    public Func<Task>? AfterCommit { get; set; }
}

// Wraps the real attachment store and runs the armed StageHook before each StageAsync, so a test can interleave an End and a Send with an upload without sleeping.
public sealed class HookedAttachmentStore(IAttachmentStore inner, StageHook hook) : IAttachmentStore
{
    public Task<IReadOnlyList<AttachmentDto>> ListAsync(Guid workItemId, CancellationToken cancellationToken = default)
        => inner.ListAsync(workItemId, cancellationToken);

    public Task<AttachmentDto> AddAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null)
        => inner.AddAsync(workItemId, name, contentType, content, source, cancellationToken, screenMockup, design);

    public Task<(AttachmentDto Attachment, ShipLean.Contracts.Blobs.BlobContent Content)> OpenAsync(Guid id, CancellationToken cancellationToken = default)
        => inner.OpenAsync(id, cancellationToken);

    public Task ArchiveAsync(Guid id, CancellationToken cancellationToken = default) => inner.ArchiveAsync(id, cancellationToken);

    public Task<Guid> ImportAsync(Guid workItemId, ImportedAttachment attachment, Stream content, CancellationToken cancellationToken = default)
        => inner.ImportAsync(workItemId, attachment, content, cancellationToken);

    public async Task<StagedAttachment> StageAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, long? maxBytes = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null)
    {
        if (hook.BeforeStage is { } run)
        {
            hook.BeforeStage = null;
            await run();
        }

        return await inner.StageAsync(workItemId, name, contentType, content, source, maxBytes, cancellationToken, screenMockup, design);
    }

    public Task<AttachmentDto> SetScreenMockupAsync(Guid id, bool screenMockup, CancellationToken cancellationToken = default)
        => inner.SetScreenMockupAsync(id, screenMockup, cancellationToken);

    public Task<AttachmentDto> SetDesignAsync(Guid id, bool design, CancellationToken cancellationToken = default)
        => inner.SetDesignAsync(id, design, cancellationToken);

    public async Task<IReadOnlyList<AttachmentDto>> CommitStagedAsync(Guid workItemId, IReadOnlyList<StagedAttachment> staged, Func<DbTransaction, CancellationToken, Task>? inTransaction = null, CancellationToken cancellationToken = default)
    {
        if (hook.BeforeCommit is { } run)
        {
            hook.BeforeCommit = null;
            await run();
        }

        var committed = await inner.CommitStagedAsync(workItemId, staged, inTransaction, cancellationToken);
        if (hook.AfterCommit is { } after)
        {
            hook.AfterCommit = null;
            await after();
        }

        return committed;
    }
}

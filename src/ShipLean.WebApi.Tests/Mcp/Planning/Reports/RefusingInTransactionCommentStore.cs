using System.Data.Common;
using ShipLean.Contracts.Comments;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Reports;

// The real comment store, except that a comment written on a caller's transaction fails: report_task's report comment, written
// inside the state move's transaction, can't be saved. Every other call goes to the real store.
internal sealed class RefusingInTransactionCommentStore(ICommentStore inner) : ICommentStore
{
    public Task<IReadOnlyList<CommentDto>> ListAsync(Guid workItemId, CancellationToken cancellationToken = default) => inner.ListAsync(workItemId, cancellationToken);

    public Task<CommentDto> AddAsync(Guid workItemId, CommentCreate create, CancellationToken cancellationToken = default) => inner.AddAsync(workItemId, create, cancellationToken);

    public Task<CommentDto> AddAsAgentAsync(Guid workItemId, CommentCreate create, string agentName, Guid authorId, CancellationToken cancellationToken = default)
        => inner.AddAsAgentAsync(workItemId, create, agentName, authorId, cancellationToken);

    public Task<CommentDto> AddAsAgentAsync(Guid workItemId, CommentCreate create, string agentName, Guid authorId, DbTransaction transaction, CancellationToken cancellationToken = default)
        => inner.AddAsAgentAsync(workItemId, create, agentName, authorId, transaction, cancellationToken);

    public Task<CommentDto> AddInTransactionAsync(Guid workItemId, CommentCreate create, string? agentName, Guid authorId, DbTransaction transaction, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("The comment could not be written.");

    public Task<CommentDto> EditAsync(Guid id, CommentEdit edit, CancellationToken cancellationToken = default) => inner.EditAsync(id, edit, cancellationToken);

    public Task ArchiveAsync(Guid id, CancellationToken cancellationToken = default) => inner.ArchiveAsync(id, cancellationToken);

    public Task<CommentDto> SupersedeAsync(Guid id, CancellationToken cancellationToken = default) => inner.SupersedeAsync(id, cancellationToken);

    public Task<Guid> ImportAsync(Guid workItemId, ImportedComment comment, CancellationToken cancellationToken = default) => inner.ImportAsync(workItemId, comment, cancellationToken);
}

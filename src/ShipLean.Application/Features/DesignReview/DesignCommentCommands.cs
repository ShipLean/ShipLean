using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.DesignReview.Comments;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Inbox;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.DesignReview;

// The comment routes under api/work-items/{id}/design/comments. Each is access first, then the gate, then the body's rules, then the work, then DesignReviewChanged(Comments) after commit.
// A comment keeps the version it was written on; resolving is by a person, in the design's current version. Page-supplied anchor text is stored and returned as text.
[RegisterPerRequest]
public sealed class DesignCommentCommands(
    IProjectAccess access, IDesignReviewGate gate, NpgsqlDataSource dataSource, ICurrentUser currentUser, TimeProvider clock,
    IDesignCommentReads reads, IDesignReviewEvents events, IUsageScope usage, IDesignMentionRecorder mentions)
{
    private const string VersionSql =
        "SELECT id, uploaded_by AS uploadedBy, design FROM attachment WHERE id = @attachmentId AND work_item_id = @workItemId AND name = @designName";

    private const string LiveSql = "SELECT id FROM attachment WHERE work_item_id = @workItemId AND name = @designName AND design AND archived_at IS NULL";

    private const string CommentSql =
        "SELECT id, design_name AS designName, parent_id AS parentId, resolved_by_agent AS resolvedByAgent FROM design_comment WHERE id = @commentId AND work_item_id = @workItemId AND archived_at IS NULL";

    private const string InsertSql =
        """
        INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, parent_id, author_id, by_agent, body, selector, anchor_name, text_start, text_end, quote, snippet, created_at)
        VALUES (@id, @workItemId, @designName, @attachmentId, @parentId, @authorId, false, @body, @selector, @anchorName, @textStart, @textEnd, @quote, @snippet, @now)
        """;

    private const string ResolveSql =
        "UPDATE design_comment SET resolved_at = @now, resolved_by = @userId, resolved_by_agent = false, resolved_in_attachment_id = @liveId WHERE id = @commentId AND resolved_at IS NULL";

    private const string ReopenSql =
        "UPDATE design_comment SET resolved_at = NULL, resolved_by = NULL, resolved_by_agent = false, resolved_in_attachment_id = NULL WHERE id = @commentId AND resolved_at IS NOT NULL";

    public async Task<DesignCommentDto> AddAsync(Guid workItemId, DesignCommentRequest request, CancellationToken cancellationToken)
    {
        var projectId = await RequireAsync(workItemId, cancellationToken);
        ValidateBody(request.Body);
        ValidateAnchor(request.Anchor);
        var designName = request.DesignName?.Trim() ?? string.Empty;
        if (designName.Length == 0)
        {
            throw ApiException.Validation("Say which design the comment is on.", "designName");
        }

        var id = Guid.NewGuid();
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var version = await connection.QuerySingleOrDefaultAsync<VersionRow>(new CommandDefinition(
                VersionSql, new { attachmentId = request.AttachmentId, workItemId, designName }, cancellationToken: cancellationToken))
                ?? throw ApiException.NotFound("There is no such version of that design.");
            if (!version.Design)
            {
                throw ApiException.NotADesign("That file is not marked as a design to review.");
            }

            var anchor = request.Anchor;
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await connection.ExecuteAsync(new CommandDefinition(
                InsertSql,
                new
                {
                    id, workItemId, designName, attachmentId = request.AttachmentId, parentId = (Guid?)null, authorId = currentUser.Id, body = request.Body.Trim(),
                    selector = anchor.Selector, anchorName = anchor.Name, textStart = anchor.TextStart, textEnd = anchor.TextEnd, quote = anchor.Quote, snippet = anchor.Snippet,
                    now = clock.GetUtcNow(),
                },
                transaction,
                cancellationToken: cancellationToken));
            await mentions.RecordAsync(transaction, id, workItemId, request.Body.Trim(), currentUser.Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            usage.AddProperty(UsageProps.ByUploader, version.UploadedBy == currentUser.Id);
        }

        await events.ChangedAsync(projectId, workItemId, designName, DesignReviewChange.Comments, cancellationToken: cancellationToken);
        return await ReadAsync(workItemId, designName, id, cancellationToken);
    }

    public async Task<DesignCommentDto> ReplyAsync(Guid workItemId, Guid commentId, DesignReplyRequest request, CancellationToken cancellationToken)
    {
        var projectId = await RequireAsync(workItemId, cancellationToken);
        ValidateBody(request.Body);
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var parent = await FindAsync(connection, workItemId, commentId, cancellationToken);
            var live = await LiveAsync(connection, workItemId, parent.DesignName, cancellationToken);
            var replyId = Guid.NewGuid();
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await connection.ExecuteAsync(new CommandDefinition(
                InsertSql,
                new
                {
                    id = replyId, workItemId, designName = parent.DesignName, attachmentId = live, parentId = (Guid?)commentId, authorId = currentUser.Id, body = request.Body.Trim(),
                    selector = (string?)null, anchorName = (string?)null, textStart = (int?)null, textEnd = (int?)null, quote = (string?)null, snippet = (string?)null,
                    now = clock.GetUtcNow(),
                },
                transaction,
                cancellationToken: cancellationToken));
            await mentions.RecordAsync(transaction, replyId, workItemId, request.Body.Trim(), currentUser.Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await events.ChangedAsync(projectId, workItemId, parent.DesignName, DesignReviewChange.Comments, cancellationToken: cancellationToken);
            return await ReadAsync(workItemId, parent.DesignName, commentId, cancellationToken);
        }
    }

    public async Task<DesignCommentDto> ResolveAsync(Guid workItemId, Guid commentId, CancellationToken cancellationToken)
    {
        var projectId = await RequireAsync(workItemId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var comment = await FindAsync(connection, workItemId, commentId, cancellationToken);
        var live = await LiveAsync(connection, workItemId, comment.DesignName, cancellationToken);
        var changed = await connection.ExecuteAsync(new CommandDefinition(
            ResolveSql, new { commentId, userId = currentUser.Id, liveId = live, now = clock.GetUtcNow() }, cancellationToken: cancellationToken));
        if (changed > 0)
        {
            await events.ChangedAsync(projectId, workItemId, comment.DesignName, DesignReviewChange.Comments, cancellationToken: cancellationToken);
        }

        return await ReadAsync(workItemId, comment.DesignName, commentId, cancellationToken);
    }

    public async Task<DesignCommentDto> ReopenAsync(Guid workItemId, Guid commentId, CancellationToken cancellationToken)
    {
        var projectId = await RequireAsync(workItemId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var comment = await FindAsync(connection, workItemId, commentId, cancellationToken);
        if (await connection.ExecuteAsync(new CommandDefinition(ReopenSql, new { commentId }, cancellationToken: cancellationToken)) == 0)
        {
            throw ApiException.Conflict("That comment is not resolved.");
        }

        usage.AddProperty(UsageProps.ResolvedByAgent, comment.ResolvedByAgent);
        await events.ChangedAsync(projectId, workItemId, comment.DesignName, DesignReviewChange.Comments, cancellationToken: cancellationToken);
        return await ReadAsync(workItemId, comment.DesignName, commentId, cancellationToken);
    }

    private async Task<Guid> RequireAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        return projectId;
    }

    // A comment, never a reply: replies are not resolved or replied to.
    private static async Task<CommentRow> FindAsync(NpgsqlConnection connection, Guid workItemId, Guid commentId, CancellationToken cancellationToken)
    {
        var row = await connection.QuerySingleOrDefaultAsync<CommentRow>(new CommandDefinition(CommentSql, new { commentId, workItemId }, cancellationToken: cancellationToken));
        return row is { ParentId: null } ? row : throw ApiException.NotFound("There is no such comment on this Feature.");
    }

    private static async Task<Guid> LiveAsync(NpgsqlConnection connection, Guid workItemId, string designName, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(LiveSql, new { workItemId, designName }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotADesign("That file is not marked as a design to review.");

    private async Task<DesignCommentDto> ReadAsync(Guid workItemId, string designName, Guid commentId, CancellationToken cancellationToken)
        => (await reads.CommentsAsync(workItemId, designName, cancellationToken)).Single(c => c.Id == commentId);

    private static void ValidateBody(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw ApiException.Validation("Write a comment.", "body");
        }

        if (body.Trim().Length > DesignReviewLimits.CommentBody)
        {
            throw ApiException.Validation($"A comment can be at most {DesignReviewLimits.CommentBody} characters.", "body");
        }
    }

    private static void ValidateAnchor(DesignAnchor? anchor)
    {
        if (anchor is null || string.IsNullOrWhiteSpace(anchor.Selector))
        {
            throw ApiException.Validation("Say which part of the design the comment is on.", "anchor.selector");
        }

        if (anchor.Selector.Length > DesignReviewLimits.Selector)
        {
            throw ApiException.Validation($"The part's selector can be at most {DesignReviewLimits.Selector} characters.", "anchor.selector");
        }

        if (anchor.Name is { Length: > DesignReviewLimits.Name })
        {
            throw ApiException.Validation($"The part's name can be at most {DesignReviewLimits.Name} characters.", "anchor.name");
        }

        if (anchor.Quote is null)
        {
            throw ApiException.Validation("Give the quoted text, empty when there is none.", "anchor.quote");
        }

        if (anchor.Quote.Length > DesignReviewLimits.Quote)
        {
            throw ApiException.Validation($"The quoted text can be at most {DesignReviewLimits.Quote} characters.", "anchor.quote");
        }

        if (anchor.Snippet is null)
        {
            throw ApiException.Validation("Give the part's snippet.", "anchor.snippet");
        }

        if (anchor.Snippet.Length > DesignReviewLimits.Snippet)
        {
            throw ApiException.Validation($"The part's snippet can be at most {DesignReviewLimits.Snippet} characters.", "anchor.snippet");
        }

        if ((anchor.TextStart is null) != (anchor.TextEnd is null) || anchor.TextStart < 0 || anchor.TextEnd < anchor.TextStart)
        {
            throw ApiException.Validation("The text range must have a start and an end, with the start first.", "anchor.textStart");
        }
    }

    private sealed record VersionRow(Guid Id, Guid? UploadedBy, bool Design);

    private sealed record CommentRow(Guid Id, string DesignName, Guid? ParentId, bool ResolvedByAgent);
}

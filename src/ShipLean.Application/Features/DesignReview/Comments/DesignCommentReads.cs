using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;
using ShipLean.Core;

namespace ShipLean.Application.Features.DesignReview.Comments;

// IDesignCommentReads over design_comment: every comment of the design across its versions, oldest first, each with its version number, its replies, whether a
// batch carried it and who resolved it. The anchor's name, quote and snippet are returned as the text they were stored as.
public sealed class DesignCommentReads(NpgsqlDataSource dataSource, TimeProvider clock, IViewerZone viewerZone) : IDesignCommentReads
{
    public const string AgentAuthor = DesignAgentName.Value;

    // The version of an attachment is its place among every row of that name on the Feature, archived ones included, oldest first (as DesignReviewPage counts it).
    private const string CommentsSql =
        """
        WITH versions AS (
            SELECT id, row_number() OVER (ORDER BY created_at, id)::int AS version FROM attachment WHERE work_item_id = @featureId AND name = @designName)
        SELECT c.id, c.parent_id AS parentId, c.attachment_id AS attachmentId, v.version, c.body, c.by_agent AS byAgent, coalesce(u.name, @agentAuthor) AS author,
               c.created_at AS createdAt, c.batch_id IS NOT NULL AS sent, c.selector, c.anchor_name AS anchorName, c.text_start AS textStart, c.text_end AS textEnd,
               c.quote, c.snippet, c.resolved_at AS resolvedAt, c.resolved_by_agent AS resolvedByAgent, CASE WHEN c.resolved_by_agent THEN @agentAuthor ELSE r.name END AS resolvedBy,
               rv.version AS resolvedInVersion
        FROM design_comment c
        JOIN versions v ON v.id = c.attachment_id
        LEFT JOIN versions rv ON rv.id = c.resolved_in_attachment_id
        LEFT JOIN app_user u ON u.id = c.author_id
        LEFT JOIN app_user r ON r.id = c.resolved_by
        WHERE c.work_item_id = @featureId AND c.design_name = @designName AND c.archived_at IS NULL
        ORDER BY c.created_at, c.id
        """;

    public async Task<IReadOnlyList<DesignCommentDto>> CommentsAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<Row>(new CommandDefinition(
            CommentsSql, new { featureId, designName, agentAuthor = AgentAuthor }, cancellationToken: cancellationToken))).ToList();
        var now = clock.GetUtcNow();
        var zone = viewerZone.Zone;
        string Label(DateTime at) => DisplayDate.Relative(new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc)), now, zone);

        var replies = rows.Where(r => r.ParentId is not null).ToLookup(r => r.ParentId!.Value);
        return [.. rows.Where(r => r.ParentId is null).Select(r => new DesignCommentDto(
            r.Id, r.AttachmentId, r.Version,
            new DesignAnchor(r.Selector!, r.AnchorName, r.TextStart, r.TextEnd, r.Quote ?? string.Empty, r.Snippet ?? string.Empty),
            r.Body, r.Author, r.ByAgent, Label(r.CreatedAt), r.Sent,
            r.ResolvedAt is { } resolvedAt ? new DesignResolvedDto(
                r.ResolvedBy ?? throw new InvalidOperationException($"Comment {r.Id} is resolved by a person but has no resolver."), r.ResolvedByAgent,
                r.ResolvedInVersion ?? throw new InvalidOperationException($"Comment {r.Id} is resolved but has no resolved version."), Label(resolvedAt)) : null,
            [.. replies[r.Id].Select(reply => new DesignReplyDto(reply.Id, reply.Body, reply.Author, reply.ByAgent, Label(reply.CreatedAt), reply.Sent))]))];
    }

    private sealed record Row(
        Guid Id, Guid? ParentId, Guid AttachmentId, int Version, string Body, bool ByAgent, string Author, DateTime CreatedAt, bool Sent, string? Selector,
        string? AnchorName, int? TextStart, int? TextEnd, string? Quote, string? Snippet, DateTime? ResolvedAt, bool ResolvedByAgent, string? ResolvedBy, int? ResolvedInVersion);
}

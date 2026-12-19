using Dapper;
using Npgsql;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Inbox;
using ShipLean.Contracts.Refs;
using ShipLean.Core;

namespace ShipLean.Application.Features.Inbox;

// The user's open @mentions in design comments and replies: design_comment_mention rows still open, on a comment that isn't
// archived, on an item not in the Removed category, in a project the user is still a live member of and that has Design and
// design review on. From is the comment's author (null for an agent's reply). Labels stay "@": the reader
// numbers them per item. Design carries the file and the thread's root comment, for the review page's link.
public sealed class DesignMentionInboxSource(NpgsqlDataSource dataSource, TimeProvider clock, IViewerZone viewerZone) : IInboxAskSource
{
    private const string OpenMentions =
        """
        m.user_id = @userId AND m.state = 'open' AND c.archived_at IS NULL
        AND p.design_enabled AND p.design_review_enabled
        AND EXISTS (SELECT 1 FROM state item_state WHERE item_state.id = wi.state_id AND item_state.category <> 'removed')
        AND EXISTS (SELECT 1 FROM project_member member
                    WHERE member.project_id = wi.project_id AND member.user_id = @userId AND member.archived_at IS NULL)
        """;

    private const string MentionJoins =
        """
        FROM design_comment_mention m
        JOIN design_comment c ON c.id = m.design_comment_id
        JOIN work_item wi ON wi.id = m.work_item_id
        JOIN project p ON p.id = wi.project_id
        """;

    public async Task<IReadOnlyList<InboxAskRow>> OpenAsync(Guid userId, Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var mentions = (await connection.QueryAsync<Row>(new CommandDefinition(
            $"""
            SELECT m.id AS mentionId, m.design_comment_id AS commentId, m.work_item_id AS workItemId, m.created_at AS createdAt,
                   c.body, c.author_id AS authorId, c.design_name AS designName, COALESCE(c.parent_id, c.id) AS rootId
            {MentionJoins}
            WHERE wi.project_id = @projectId AND {OpenMentions}
            """,
            new { userId, projectId }, cancellationToken: cancellationToken))).ToList();
        var authorIds = mentions.Select(m => m.AuthorId).OfType<Guid>().Distinct().ToArray();
        var authors = (await connection.QueryAsync<UserRef>(new CommandDefinition(
            $"SELECT {UserRefs.Columns} FROM app_user u WHERE u.id = ANY(@authorIds)",
            new { authorIds }, cancellationToken: cancellationToken))).ToDictionary(u => u.Id);

        return [.. mentions.Select(m => new InboxAskRow(m.WorkItemId, new InboxAskDto(
            InboxAskKind.Mention, "@", m.CreatedAt, DisplayDate.Relative(m.CreatedAt, clock.GetUtcNow(), viewerZone.Zone),
            m.AuthorId is { } author ? authors[author] : null, null, null, null,
            new InboxMentionDto(m.MentionId, m.CommentId, MentionInboxSource.Excerpt(m.Body), new InboxMentionDesignDto(m.DesignName, m.RootId)),
            null)))];
    }

    public async Task<IReadOnlyDictionary<Guid, int>> OpenCountsByProjectAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var counts = await connection.QueryAsync<(Guid ProjectId, int Count)>(new CommandDefinition(
            $"SELECT wi.project_id, count(*)::int {MentionJoins} WHERE {OpenMentions} GROUP BY wi.project_id",
            new { userId }, cancellationToken: cancellationToken));
        return counts.ToDictionary(c => c.ProjectId, c => c.Count);
    }

    public async Task<bool> EverAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM design_comment_mention WHERE user_id = @userId)",
            new { userId }, cancellationToken: cancellationToken));
    }

    private sealed record Row(
        Guid MentionId, Guid CommentId, Guid WorkItemId, DateTimeOffset CreatedAt, string Body, Guid? AuthorId,
        string DesignName, Guid RootId);
}

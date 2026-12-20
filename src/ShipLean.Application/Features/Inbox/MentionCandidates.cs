using System.Data.Common;
using Dapper;
using ShipLean.Contracts.Inbox;
using ShipLean.Contracts.IssueIntake;

namespace ShipLean.Application.Features.Inbox;

// The live members of a work item's project that a comment body @mentions (MentionText.Find over the project's members). A comment
// mirrored from GitHub (agentName with the mirrored prefix) mentions no one; an agent's own comment may name its author.
public static class MentionCandidates
{
    public static async Task<IReadOnlyList<Guid>> FindAsync(
        DbTransaction transaction, Guid workItemId, string body, Guid? authorUserId, string? agentName, CancellationToken cancellationToken)
    {
        if (agentName is not null && agentName.StartsWith(MirroredComment.AgentNamePrefix, StringComparison.Ordinal))
        {
            return [];
        }

        var members = await transaction.Connection!.QueryAsync<MentionCandidate>(new CommandDefinition(
            """
            SELECT u.id AS UserId, u.name AS Name
            FROM work_item w
            JOIN project_member m ON m.project_id = w.project_id AND m.archived_at IS NULL
            JOIN app_user u ON u.id = m.user_id
            WHERE w.id = @workItemId
            """,
            new { workItemId },
            transaction,
            cancellationToken: cancellationToken));
        return MentionText.Find(body, [.. members], agentName is null ? authorUserId : null);
    }
}

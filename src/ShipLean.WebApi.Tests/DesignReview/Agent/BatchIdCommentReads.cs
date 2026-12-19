using Dapper;
using Npgsql;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.WebApi.Tests.DesignReview.Agent;

// Stands in for the comments lane's reads until it lands: the design's top-level comments with Sent read from batch_id, which is all the Sent-flag tests look at.
public sealed class BatchIdCommentReads(NpgsqlDataSource dataSource) : IDesignCommentReads
{
    public async Task<IReadOnlyList<DesignCommentDto>> CommentsAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<(Guid Id, Guid AttachmentId, string Body, bool Sent)>(new CommandDefinition(
            "SELECT id, attachment_id, body, batch_id IS NOT NULL FROM design_comment WHERE work_item_id = @featureId AND design_name = @designName AND parent_id IS NULL AND archived_at IS NULL ORDER BY created_at, id",
            new { featureId, designName }, cancellationToken: cancellationToken));
        return rows.Select(r => new DesignCommentDto(
            r.Id, r.AttachmentId, 1, new DesignAnchor(string.Empty, null, null, null, string.Empty, string.Empty), r.Body, "Joel", false, "now", r.Sent, null, [])).ToList();
    }
}

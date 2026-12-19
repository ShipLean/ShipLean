using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;
using ShipLean.Core;

namespace ShipLean.Application.Features.DesignReview.Agent;

// The batches as the page lists them: one by id, or every one of a design, oldest first. Callers settle stale batches first, so the stored state is the state.
public static class DesignBatchRows
{
    private const string Sql =
        """
        SELECT b.id, (SELECT count(*)::int FROM attachment v WHERE v.work_item_id = b.work_item_id AND v.name = b.design_name AND (v.created_at, v.id) <= (d.created_at, d.id)) AS version, u.name AS sentBy, b.created_at AS createdAt, b.state, b.detail,
               (SELECT count(*)::int FROM attachment v WHERE v.work_item_id = b.work_item_id AND v.name = b.design_name AND b.returned_attachment_id IS NOT NULL
                  AND (v.created_at, v.id) <= (r.created_at, r.id)) AS returnedVersion,
               (SELECT count(*)::int FROM design_answer a WHERE a.batch_id = b.id) AS answers,
               (SELECT count(*)::int FROM design_comment c WHERE c.batch_id = b.id) AS comments
        FROM design_batch b JOIN app_user u ON u.id = b.sent_by JOIN attachment d ON d.id = b.attachment_id LEFT JOIN attachment r ON r.id = b.returned_attachment_id
        WHERE b.work_item_id = (SELECT work_item_id FROM design_batch WHERE id = @batchId) AND b.design_name = (SELECT design_name FROM design_batch WHERE id = @batchId)
        ORDER BY b.created_at, b.id
        """;

    private const string DesignSql =
        """
        SELECT b.id, (SELECT count(*)::int FROM attachment v WHERE v.work_item_id = b.work_item_id AND v.name = b.design_name AND (v.created_at, v.id) <= (d.created_at, d.id)) AS version, u.name AS sentBy, b.created_at AS createdAt, b.state, b.detail,
               (SELECT count(*)::int FROM attachment v WHERE v.work_item_id = b.work_item_id AND v.name = b.design_name AND b.returned_attachment_id IS NOT NULL
                  AND (v.created_at, v.id) <= (r.created_at, r.id)) AS returnedVersion,
               (SELECT count(*)::int FROM design_answer a WHERE a.batch_id = b.id) AS answers,
               (SELECT count(*)::int FROM design_comment c WHERE c.batch_id = b.id) AS comments
        FROM design_batch b JOIN app_user u ON u.id = b.sent_by JOIN attachment d ON d.id = b.attachment_id LEFT JOIN attachment r ON r.id = b.returned_attachment_id
        WHERE b.work_item_id = @featureId AND b.design_name = @name
        ORDER BY b.created_at, b.id
        """;

    public static async Task<IReadOnlyList<DesignBatchDto>> ReadAsync(
        NpgsqlConnection connection, Guid? batchId, Guid? featureId, string? name, DateTimeOffset now, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        var rows = batchId is { } id
            ? await connection.QueryAsync<Row>(new CommandDefinition(Sql, new { batchId = id }, cancellationToken: cancellationToken))
            : await connection.QueryAsync<Row>(new CommandDefinition(DesignSql, new { featureId, name }, cancellationToken: cancellationToken));
        var all = rows.Select(r => new DesignBatchDto(
            r.Id, r.Version, r.SentBy, DisplayDate.Relative(new DateTimeOffset(DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc)), now, zone),
            Enum.Parse<DesignBatchState>(r.State, ignoreCase: true), r.Detail, r.ReturnedVersion == 0 ? null : r.ReturnedVersion, r.Answers, r.Comments)).ToList();
        return batchId is { } wanted ? all.Where(b => b.Id == wanted).ToList() : all;
    }

    private sealed record Row(Guid Id, int Version, string SentBy, DateTime CreatedAt, string State, string? Detail, int ReturnedVersion, int Answers, int Comments);
}

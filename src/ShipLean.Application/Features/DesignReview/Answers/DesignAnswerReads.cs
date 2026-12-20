using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Core;

namespace ShipLean.Application.Features.DesignReview.Answers;

// The Asks and Answers of the review page. Asks are the decisions and questions the design's current version names (a scan of its stored HTML) that the
// Feature has; Answers are every answer confirmed for the design name, oldest first, Sent once a batch holds them. Reaches Asks and the attachment store
// only through Contracts.
public sealed class DesignAnswerReads(IItemAsks itemAsks, IAttachmentStore attachments, NpgsqlDataSource dataSource, TimeProvider clock, IViewerZone viewerZone) : IDesignAnswerReads
{
    private const string AnswersSql =
        """
        SELECT a.id, a.question, a.value, a.label, a.recorded_as AS recordedAs, coalesce(u.name, '') AS author, a.created_at AS createdAt, a.batch_id IS NOT NULL AS sent
        FROM design_answer a LEFT JOIN app_user u ON u.id = a.author_id
        WHERE a.work_item_id = @featureId AND a.design_name = @designName
        ORDER BY a.created_at, a.id
        """;

    public async Task<IReadOnlyList<DesignAskDto>> AsksAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        var page = (await attachments.ListAsync(featureId, cancellationToken)).FirstOrDefault(a => a.Design && a.Name == designName);
        if (page is null)
        {
            return [];
        }

        string html;
        var (_, blob) = await attachments.OpenAsync(page.Id, cancellationToken);
        await using (blob.Content)
        {
            using var reader = new StreamReader(blob.Content);
            html = await reader.ReadToEndAsync(cancellationToken);
        }

        var refs = DesignAskScan.Refs(html);
        if (refs.Count == 0)
        {
            return [];
        }

        var onFeature = await itemAsks.GetAsync(featureId, cancellationToken);
        return refs.Select(r => DesignAskCatalogue.Find(onFeature, r)).OfType<DesignAskDto>().ToList();
    }

    public async Task<IReadOnlyList<DesignAnswerDto>> AnswersAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition(AnswersSql, new { featureId, designName }, cancellationToken: cancellationToken));
        var now = clock.GetUtcNow();
        return rows.Select(r => new DesignAnswerDto(
            r.Id, r.Question, r.Value, r.Label, Enum.Parse<DesignAnswerRecord>(r.RecordedAs, ignoreCase: true), r.Author,
            DisplayDate.Relative(new DateTimeOffset(DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc)), now, viewerZone.Zone), r.Sent)).ToList();
    }

    private sealed record Row(Guid Id, string? Question, string Value, string Label, string RecordedAs, string Author, DateTime CreatedAt, bool Sent);
}

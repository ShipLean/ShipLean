using Dapper;
using Npgsql;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Agent;

// Which of the ticked ids a batch keeps (C6), and the rows behind them. The server keeps only what is still unsent or open: an answer or a reply never goes twice, an
// open comment may go again (older open comments are offered unticked). When no session is live a fresh one starts with nothing in its head, so every answer and every
// open comment goes, sent before or not.
public static class DesignBatchItemReader
{
    private const string AnswersSql =
        """
        SELECT a.id, a.question, a.value, a.label, u.name AS author, a.batch_id IS NULL AS unsent
        FROM design_answer a JOIN app_user u ON u.id = a.author_id
        WHERE a.work_item_id = @featureId AND a.design_name = @name
        ORDER BY a.created_at, a.id
        """;

    private const string CommentsSql =
        """
        SELECT c.id, c.parent_id AS parentId, coalesce(u.name, @agentName) AS author, c.by_agent AS byAgent, c.body, c.selector, c.anchor_name AS anchorName,
               c.text_start AS textStart, c.text_end AS textEnd, c.quote, c.snippet, c.batch_id IS NULL AS unsent, c.resolved_at IS NULL AS open,
               (SELECT count(*)::int FROM attachment v WHERE v.work_item_id = c.work_item_id AND v.name = c.design_name AND (v.created_at, v.id) <= (a.created_at, a.id)) AS version
        FROM design_comment c JOIN attachment a ON a.id = c.attachment_id LEFT JOIN app_user u ON u.id = c.author_id
        WHERE c.work_item_id = @featureId AND c.design_name = @name AND c.archived_at IS NULL
        ORDER BY c.created_at, c.id
        """;

    public static async Task<DesignBatchItems> ReadAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid featureId, string name, IReadOnlyCollection<Guid> ticked, bool fresh, CancellationToken cancellationToken)
    {
        var answerRows = await connection.QueryAsync<AnswerRow>(new CommandDefinition(AnswersSql, new { featureId, name }, transaction, cancellationToken: cancellationToken));
        var answers = answerRows.Where(a => ticked.Contains(a.Id) && (a.Unsent || fresh)).ToList();

        var rows = (await connection.QueryAsync<CommentRow>(new CommandDefinition(CommentsSql, new { featureId, name, agentName = DesignAgentName.Value }, transaction, cancellationToken: cancellationToken))).ToList();
        var byId = rows.ToDictionary(r => r.Id);
        bool Kept(CommentRow row) => ticked.Contains(row.Id) && (row.ParentId is null ? row.Unsent || row.Open : row.Unsent || (fresh && byId.TryGetValue(row.ParentId.Value, out var parent) && parent.Open));

        var keptReplies = rows.Where(r => r.ParentId is not null && Kept(r)).ToList();
        var keptTopLevel = rows.Where(r => r.ParentId is null && Kept(r)).ToList();
        var threadIds = keptTopLevel.Select(r => r.Id).Concat(keptReplies.Select(r => r.ParentId!.Value)).ToHashSet();
        var threads = rows
            .Where(r => r.ParentId is null && threadIds.Contains(r.Id))
            .Select(top => new DesignBatchThread(
                top.Id, top.Author, top.Version,
                new DesignAnchor(top.Selector ?? string.Empty, top.AnchorName, top.TextStart, top.TextEnd, top.Quote ?? string.Empty, top.Snippet ?? string.Empty),
                top.Body, Kept(top),
                rows.Where(r => r.ParentId == top.Id).Select(r => new DesignBatchReply(r.Id, r.Author, r.ByAgent, r.Body, Kept(r))).ToList()))
            .ToList();

        return new DesignBatchItems(
            answers.Select(a => new DesignBatchAnswer(a.Id, a.Question, a.Value, a.Label, a.Author)).ToList(), threads,
            answers.Where(a => a.Unsent).Select(a => a.Id).ToList(),
            keptTopLevel.Concat(keptReplies).Where(r => r.Unsent).Select(r => r.Id).ToList());
    }

    // The ids of everything the next batch would carry by default (D16), and of the open comments sent before.
    public static async Task<(IReadOnlyList<Guid> Next, IReadOnlyList<Guid> OlderOpen)> OfferedAsync(
        NpgsqlConnection connection, Guid featureId, string name, bool fresh, CancellationToken cancellationToken)
    {
        var answers = await connection.QueryAsync<AnswerRow>(new CommandDefinition(AnswersSql, new { featureId, name }, cancellationToken: cancellationToken));
        var rows = (await connection.QueryAsync<CommentRow>(new CommandDefinition(CommentsSql, new { featureId, name, agentName = DesignAgentName.Value }, cancellationToken: cancellationToken))).ToList();
        var byId = rows.ToDictionary(r => r.Id);

        // The agent's own replies are not new input for it.
        bool Offered(CommentRow row) => !row.ByAgent && (row.Unsent || (fresh && row.ParentId is null && row.Open)
            || (fresh && row.ParentId is { } parentId && byId.TryGetValue(parentId, out var parent) && parent.Open));
        var next = answers.Where(a => a.Unsent || fresh).Select(a => a.Id).Concat(rows.Where(Offered).Select(r => r.Id)).ToList();
        IReadOnlyList<Guid> older = fresh ? [] : rows.Where(r => r.ParentId is null && !r.Unsent && r.Open).Select(r => r.Id).ToList();
        return (next, older);
    }

    private sealed record AnswerRow(Guid Id, string? Question, string Value, string Label, string Author, bool Unsent);

    private sealed record CommentRow(
        Guid Id, Guid? ParentId, string Author, bool ByAgent, string Body, string? Selector, string? AnchorName, int? TextStart, int? TextEnd, string? Quote, string? Snippet,
        bool Unsent, bool Open, int Version);
}

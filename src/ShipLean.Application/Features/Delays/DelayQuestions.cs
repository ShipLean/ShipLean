using Dapper;
using Npgsql;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Delays;

// One item per sprint holds a question per delay, so they reach the Inbox of the person who closed the sprint. Asking again finds
// the item through the questions an earlier analysis of the sprint kept, or by its title when none was stored, and each question
// by its opening words. Calls for one sprint take turns, so two analyses saved at once make one item and one question per delay.
public sealed class DelayQuestions(NpgsqlDataSource dataSource, IWorkItemStore workItems, IQuestionWrites questions) : IDelayQuestions
{
    public async Task<DelayQuestionsAsked?> AskAsync(
        Guid projectId, Guid sprintId, Guid fallbackOwner, IReadOnlyList<FeatureDelay> unexplained, CancellationToken cancellationToken)
    {
        if (unexplained.Count == 0)
        {
            return null;
        }

        // Held on a connection of its own to the end of the call. The key is this class's own: nothing it calls takes it, so it can
        // be held across IWorkItemStore's project lock.
        await using var turn = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var turnTransaction = await turn.BeginTransactionAsync(cancellationToken);
        await turn.ExecuteAsync(new CommandDefinition(
            "SELECT pg_advisory_xact_lock(hashtextextended('delay_questions:' || @sprintId::text, 0))",
            new { sprintId }, turnTransaction, cancellationToken: cancellationToken));

        var item = await GetOrCreateItemAsync(projectId, sprintId, fallbackOwner, cancellationToken);
        var asked = new List<DelayQuestion>(unexplained.Count);
        foreach (var delay in unexplained)
        {
            var id = await FindQuestionAsync(item.Id, delay, cancellationToken) ?? await AskOneAsync(item.Id, delay, cancellationToken);
            asked.Add(new DelayQuestion(delay.FeatureId, delay.Kind, id));
        }

        return new DelayQuestionsAsked(item.Key, asked);
    }

    private async Task<Item> GetOrCreateItemAsync(Guid projectId, Guid sprintId, Guid fallbackOwner, CancellationToken cancellationToken)
    {
        SprintRow sprint;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            // closed_by has no foreign key: it counts only while that person is still a member.
            sprint = await connection.QuerySingleAsync<SprintRow>(new CommandDefinition(
                """
                SELECT s.name AS Name, m.user_id AS Closer
                FROM sprint s
                LEFT JOIN project_member m ON m.project_id = s.project_id AND m.user_id = s.closed_by AND m.archived_at IS NULL
                WHERE s.id = @sprintId AND s.project_id = @projectId
                """,
                new { sprintId, projectId }, cancellationToken: cancellationToken));
        }

        var title = $"{sprint.Name.Trim()}: delays to explain";
        var owner = sprint.Closer ?? fallbackOwner;
        if (await FindItemAsync(projectId, sprintId, title, cancellationToken) is { } existing)
        {
            await AssignAsync(projectId, existing.Id, owner, sprint.Closer is not null, cancellationToken);
            return existing;
        }

        var written = await workItems.CreateAsync(
            new WorkItemCreate(projectId, WorkItemTypeId.Bau, title, null, null, new WorkItemChanges { Assignee = new(owner) }),
            ByShipLean(),
            cancellationToken);
        return new Item(written.Written!.Id, written.Written.Key);
    }

    // Webhook origin is the write with no acting person: the history says ShipLean made it.
    private static WriteOptions ByShipLean() => WriteOptions.FromWebhook("ShipLean delay questions");

    // The item that holds the questions of an earlier analysis, so a renamed item or sprint is still found; else the one with the title.
    private async Task<Item?> FindItemAsync(Guid projectId, Guid sprintId, string title, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var asked = await connection.QueryFirstOrDefaultAsync<Item>(new CommandDefinition(
            """
            SELECT wi.id AS Id, wi.key AS Key
            FROM retro_analysis a
            JOIN retro_analysis_delay d ON d.analysis_id = a.id
            JOIN question q ON q.id = d.question_id
            JOIN work_item wi ON wi.id = q.work_item_id
            JOIN state s ON s.id = wi.state_id
            WHERE a.sprint_id = @sprintId AND a.scope_kind = 'sprint' AND a.archived_at IS NULL
              AND wi.project_id = @projectId AND s.category <> 'removed'
            ORDER BY a.created_at DESC
            """,
            new { projectId, sprintId }, cancellationToken: cancellationToken));
        return asked ?? await connection.QueryFirstOrDefaultAsync<Item>(new CommandDefinition(
            """
            SELECT wi.id AS Id, wi.key AS Key
            FROM work_item wi
            JOIN state s ON s.id = wi.state_id
            WHERE wi.project_id = @projectId AND wi.type = 'bau' AND wi.title = @title AND s.category <> 'removed'
            ORDER BY wi.number
            """,
            new { projectId, title }, cancellationToken: cancellationToken));
    }

    // A member a person chose keeps the item. It moves when nobody who can see the questions has it, or to the closer while the
    // assignee is still ShipLean's own choice. A write that lost to another one looks again.
    private async Task AssignAsync(Guid projectId, Guid itemId, Guid owner, bool ownerIsCloser, CancellationToken cancellationToken)
    {
        WriteOutcome outcome;
        do
        {
            var item = await workItems.GetAsync(itemId, cancellationToken);
            if (item.AssigneeId == owner)
            {
                return;
            }

            if (item.AssigneeId is { } assignee && await IsMemberAsync(projectId, assignee, cancellationToken)
                && !(ownerIsCloser && await AssignedByShipLeanAsync(itemId, cancellationToken)))
            {
                return;
            }

            outcome = await workItems.PatchAsync(
                itemId, new WorkItemPatch(item.Revision, new WorkItemChanges { Assignee = new(owner) }), ByShipLean(), cancellationToken);
        }
        while (outcome.Conflict is not null);
    }

    private async Task<bool> IsMemberAsync(Guid projectId, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM project_member WHERE project_id = @projectId AND user_id = @userId AND archived_at IS NULL)",
            new { projectId, userId }, cancellationToken: cancellationToken));
    }

    // ShipLean's own writes have no author in the history.
    private async Task<bool> AssignedByShipLeanAsync(Guid itemId, CancellationToken cancellationToken)
    {
        var revisions = await workItems.GetRevisionsAsync(itemId, cancellationToken);
        return revisions.LastOrDefault(revision => revision.Changes.Any(change => change.Field == FieldIds.Assignee))?.ChangedBy is null;
    }

    // The question already asked about this delay, unless it was withdrawn.
    private async Task<Guid?> FindQuestionAsync(Guid itemId, FeatureDelay delay, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
            """
            SELECT id FROM question
            WHERE work_item_id = @itemId AND state IN ('open', 'answered') AND starts_with(text, @opening)
            ORDER BY number DESC
            """,
            new { itemId, opening = DelayQuestionText.Opening(delay.FeatureKey, delay.Kind) }, cancellationToken: cancellationToken));
    }

    // No options: the server doesn't guess causes.
    private async Task<Guid> AskOneAsync(Guid itemId, FeatureDelay delay, CancellationToken cancellationToken)
    {
        var asked = await questions.AskAsync(itemId, DelayQuestionText.For(delay), null, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<Guid>(new CommandDefinition(
            "SELECT id FROM question WHERE work_item_id = @itemId AND number = @number",
            new { itemId, number = asked.Number }, cancellationToken: cancellationToken));
    }

    private sealed record SprintRow(string Name, Guid? Closer);

    private sealed record Item(Guid Id, string Key);
}

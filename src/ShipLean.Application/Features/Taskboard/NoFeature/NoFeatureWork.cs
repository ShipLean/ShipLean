using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Taskboard.NoFeature;

// The one rule for what has no Feature, shared by the Task boards list, the No Feature board and its moves, so that they
// cannot disagree. Nothing Removed or in an intake (Triage) state is here, whatever its sprint, and action items never are. A
// story or bug is here when no live Feature is above it at any depth, as in the backlog, so it is never also on a Feature's
// board. A task is loose when it has no parent, a Removed one counting as none. Callers check project access first.
[RegisterPerRequest]
public sealed class NoFeatureWork(NpgsqlDataSource dataSource, ITokenEstimates estimates)
{
    private const string Sql =
        """
        WITH RECURSIVE covered (id) AS (
            -- The live Features and every Feature under one, Removed or not: a story or bug under any of them has a live Feature above it.
            SELECT f.id FROM work_item f JOIN state fs ON fs.id = f.state_id
            WHERE f.project_id = @projectId AND f.type = 'feature' AND fs.category <> 'removed'
            UNION
            SELECT c.id FROM covered u JOIN work_item c ON c.parent_id = u.id WHERE c.project_id = @projectId AND c.type = 'feature'
        )
        SELECT w.id, w.type, s.category AS stateCategory, w.story_points AS points
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        LEFT JOIN work_item p ON p.id = w.parent_id
        LEFT JOIN state ps ON ps.id = p.state_id
        WHERE w.project_id = @projectId AND w.type IN ('story', 'bug', 'task') AND s.category <> 'removed' AND NOT s.is_intake
          AND (@ids::uuid[] IS NULL OR w.id = ANY(@ids))
          AND (w.parent_id IS NULL OR CASE WHEN w.type = 'task' THEN ps.category = 'removed' ELSE w.parent_id NOT IN (SELECT id FROM covered) END)
        """;

    public async Task<NoFeatureItems> ReadAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var items = await ItemsAsync(projectId, null, cancellationToken);
        var stories = items.Where(i => i.Type != "task").ToList();
        var storyIds = stories.Select(i => i.Id).ToHashSet();
        var looseIds = items.Where(i => i.Type == "task").Select(i => i.Id).ToHashSet();
        var tokens = await estimates.ForAsync(projectId, storyIds, cancellationToken);
        return new NoFeatureItems(storyIds, looseIds, Summary(stories, looseIds.Count, tokens));
    }

    // The work with no Feature, or only that among the given ids: enough to check a move, without the summary.
    public async Task<IReadOnlyList<NoFeatureItem>> ItemsAsync(Guid projectId, IReadOnlyCollection<Guid>? ids, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return [.. await connection.QueryAsync<NoFeatureItem>(new CommandDefinition(Sql, new { projectId, ids = ids?.ToArray() }, cancellationToken: cancellationToken))];
    }

    // A token project totals tokens and shows no points. Points are null when none of the stories and bugs has any.
    private static NoFeatureSummaryDto Summary(List<NoFeatureItem> stories, int looseTasks, IReadOnlyDictionary<Guid, TokenEstimateDto>? tokens)
    {
        var closed = stories.Where(s => s.StateCategory == "completed").ToList();
        var inProgress = stories.Where(s => s.StateCategory is "inProgress" or "resolved").ToList();
        var anyPoints = tokens is null && stories.Any(s => s.Points is not null);
        decimal? Points(List<NoFeatureItem> of) => anyPoints ? of.Sum(s => s.Points ?? 0) : null;
        return new NoFeatureSummaryDto(
            closed.Count, inProgress.Count, stories.Count, Points(closed), Points(inProgress), Points(stories), looseTasks,
            tokens is null ? null : TokenTotals.Total(tokens.Values));
    }
}

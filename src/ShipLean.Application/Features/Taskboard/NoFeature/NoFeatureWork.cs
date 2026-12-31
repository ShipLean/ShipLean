using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Taskboard.NoFeature;

// The one rule for what has no Feature, shared by the Task boards list, the No Feature board and its moves, so that they
// cannot disagree. A story, bug or task is here when it is not Removed and has no parent, a Removed parent counting as none.
// Its sprint does not matter. Action items are never here. Callers check project access first.
[RegisterPerRequest]
public sealed class NoFeatureWork(NpgsqlDataSource dataSource, ITokenEstimates estimates)
{
    private const string Sql =
        """
        SELECT w.id, w.type, s.category AS stateCategory, w.story_points AS points
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        LEFT JOIN work_item p ON p.id = w.parent_id
        LEFT JOIN state ps ON ps.id = p.state_id
        WHERE w.project_id = @projectId AND w.type IN ('story', 'bug', 'task') AND s.category <> 'removed'
          AND (w.parent_id IS NULL OR ps.category = 'removed')
        """;

    public async Task<NoFeatureItems> ReadAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var items = await ItemsAsync(projectId, cancellationToken);
        var stories = items.Where(i => i.Type != "task").ToList();
        var storyIds = stories.Select(i => i.Id).ToHashSet();
        var looseIds = items.Where(i => i.Type == "task").Select(i => i.Id).ToHashSet();
        var tokens = await estimates.ForAsync(projectId, storyIds, cancellationToken);
        return new NoFeatureItems(storyIds, looseIds, Summary(stories, looseIds.Count, tokens));
    }

    private async Task<IReadOnlyList<NoFeatureItem>> ItemsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return [.. await connection.QueryAsync<NoFeatureItem>(new CommandDefinition(Sql, new { projectId }, cancellationToken: cancellationToken))];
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

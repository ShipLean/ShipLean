using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Taskboard.NoFeature;
using ShipLean.Application.Features.WorkItems.Reads.Tree;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Taskboard.TaskBoards;

// The Task boards list: one row per unfinished Feature that has no unfinished Feature above it, then the work with no Feature.
// Each row's numbers are what that Feature's board shows in its header (FeatureBoardViews): everything under the Feature that
// is not Removed, walking through Removed items. A Feature in an intake (Triage) state is not listed, and does not hide one
// under it. The same number of queries whatever the number of Features. Callers read it as a member.
[RegisterPerRequest]
public sealed class TaskBoardViews(IProjectAccess access, NoFeatureWork work, ITokenEstimates estimates, NpgsqlDataSource dataSource)
{
    // Removed Features are read too: the way up from a Feature goes through them.
    private const string FeaturesSql =
        """
        SELECT w.id, w.parent_id AS parentId, w.key, w.title, s.id AS stateId, s.name AS stateName, s.category AS stateCategory, s.is_intake AS isIntake
        FROM work_item w JOIN state s ON s.id = w.state_id
        WHERE w.project_id = @projectId AND w.type = 'feature'
        ORDER BY w.backlog_order, w.id
        """;

    private const string CountsSql =
        $"""
        {TreeSql.DescendantsCte}
        SELECT t.root_id AS rootId,
               count(*) FILTER (WHERE w.type = 'feature')::int AS featuresUnder,
               count(*) FILTER (WHERE w.type = ANY(@storyTypes))::int AS storiesTotal,
               count(*) FILTER (WHERE w.type = ANY(@storyTypes) AND {TreeSql.Closed})::int AS storiesClosed,
               count(*) FILTER (WHERE w.type = ANY(@storyTypes) AND s.category IN ('inProgress', 'resolved'))::int AS storiesInProgress,
               sum(w.story_points) FILTER (WHERE w.type = ANY(@storyTypes)) AS pointsTotal,
               sum(w.story_points) FILTER (WHERE w.type = ANY(@storyTypes) AND {TreeSql.Closed}) AS pointsDone,
               sum(w.story_points) FILTER (WHERE w.type = ANY(@storyTypes) AND s.category IN ('inProgress', 'resolved')) AS pointsInProgress
        FROM tree t JOIN work_item w ON w.id = t.id
        JOIN state s ON s.id = w.state_id
        WHERE {TreeSql.Live}
        GROUP BY t.root_id
        """;

    public async Task<TaskBoardsDto> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var (features, counts) = await ReadAsync(projectId, cancellationToken);
        var tokens = await estimates.ForAsync(projectId, features.Select(f => f.Id).ToList(), cancellationToken);
        var noFeature = await work.ReadAsync(projectId, cancellationToken);
        return new TaskBoardsDto(
            [.. features.Select(f => Row(f, counts.GetValueOrDefault(f.Id) ?? new CountsRow(f.Id, 0, 0, 0, 0, null, null, null), tokens))], noFeature.Summary);
    }

    private async Task<(List<FeatureRow> Listed, Dictionary<Guid, CountsRow> Counts)> ReadAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var all = (await connection.QueryAsync<FeatureRow>(new CommandDefinition(FeaturesSql, new { projectId }, cancellationToken: cancellationToken))).ToList();
        var byId = all.ToDictionary(f => f.Id);
        // Started ones first; the sort is stable, so each group stays in backlog order.
        var listed = all.Where(f => IsUnfinished(f) && !HasUnfinishedAbove(f, byId))
            .OrderBy(f => f.StateCategory == "proposed")
            .ToList();
        var counts = await connection.QueryAsync<CountsRow>(new CommandDefinition(
            CountsSql,
            new { projectId, roots = listed.Select(f => f.Id).ToArray(), storyTypes = WorkItemTypeRules.StoryLevelDb.ToArray() },
            cancellationToken: cancellationToken));
        return (listed, counts.ToDictionary(c => c.RootId));
    }

    private static bool IsUnfinished(FeatureRow feature) => feature.StateCategory is not ("completed" or "removed") && !feature.IsIntake;

    private static bool HasUnfinishedAbove(FeatureRow feature, Dictionary<Guid, FeatureRow> features)
    {
        var seen = new HashSet<Guid> { feature.Id };
        for (var above = feature.ParentId; above is { } id && seen.Add(id) && features.TryGetValue(id, out var parent); above = parent.ParentId)
        {
            if (IsUnfinished(parent))
            {
                return true;
            }
        }

        return false;
    }

    // A token project shows the Feature's own token total, as its board's header does, and no points.
    private static TaskBoardFeatureDto Row(FeatureRow feature, CountsRow counts, IReadOnlyDictionary<Guid, TokenEstimateDto>? tokens)
    {
        var anyPoints = tokens is null && counts.PointsTotal is not null;
        decimal? Points(decimal? sum) => anyPoints ? sum ?? 0 : null;
        return new TaskBoardFeatureDto(
            feature.Key, feature.Title,
            new StateRef(feature.StateId, feature.StateName, Enum.Parse<StateCategory>(feature.StateCategory, ignoreCase: true)),
            counts.FeaturesUnder, counts.StoriesClosed, counts.StoriesInProgress, counts.StoriesTotal,
            Points(counts.PointsDone), Points(counts.PointsInProgress), Points(counts.PointsTotal),
            tokens is null ? null : TokenTotals.Total([tokens[feature.Id]]));
    }

    private sealed record FeatureRow(Guid Id, Guid? ParentId, string Key, string Title, Guid StateId, string StateName, string StateCategory, bool IsIntake);

    private sealed record CountsRow(
        Guid RootId, int FeaturesUnder, int StoriesTotal, int StoriesClosed, int StoriesInProgress, decimal? PointsTotal, decimal? PointsDone,
        decimal? PointsInProgress);
}

using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using Npgsql;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Sprints.Metrics;

public sealed partial class SprintMetrics
{
    public async Task<IReadOnlyList<SprintItemOutcomeDto>> GetSprintItemsAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var sprint = await connection.QuerySingleOrDefaultAsync<SprintInfo>(new CommandDefinition(MetricsSql.SelectSprint, new { sprintId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such sprint.");
        var rows = await connection.QueryAsync<OutcomeRow>(new CommandDefinition(
            MetricsSql.Items, new { sprintId, sprint.ProjectId, sprintField = FieldIds.Sprint, stateField = FieldIds.State, storyLevel = WorkItemTypeRules.StoryLevelDb }, cancellationToken: cancellationToken));
        return [.. rows.Select(row => new SprintItemOutcomeDto(
            row.Id, row.Key, row.Title, Enum.Parse<WorkItemTypeId>(row.Type, ignoreCase: true), row.Points, row.Committed, row.Added, row.Completed, row.Carried))];
    }

    // The total of a group of items (SHIP-177 C3): what each shows and has left, added up. No item may be under another of
    // the group (D21): the sprint's stories, bugs and action items can't be, as each sits under a Feature only.
    public static TokenTotalDto Total(IEnumerable<TokenEstimateDto> items)
    {
        var all = items.ToList();
        return new TokenTotalDto(all.Sum(t => t.Own ?? t.ChildSum ?? 0), all.Sum(t => t.Left), all.Sum(Missing));
    }

    // 0 with an estimate of its own, 1 with no estimate and nothing under it, otherwise what is unestimated under it.
    private static int Missing(TokenEstimateDto item) => item switch
    {
        { Own: not null } => 0,
        { ChildSum: null, Unestimated: 0 } => 1,
        _ => item.Unestimated,
    };

    private async Task<TokenTotalDto> TokensAsync(NpgsqlConnection connection, SprintInfo sprint, CancellationToken cancellationToken)
    {
        var ids = await connection.QueryAsync<Guid>(new CommandDefinition(
            MetricsSql.SprintItemIds, new { sprintId = sprint.Id, storyLevel = WorkItemTypeRules.StoryLevelDb }, cancellationToken: cancellationToken));
        var tokens = await estimates.ForAsync(sprint.ProjectId, [.. ids], cancellationToken);
        return Total(tokens!.Values);
    }

    private sealed record OutcomeRow(Guid Id, string Key, string Title, string Type, decimal? Points, bool Committed, bool Added, bool Completed, bool Carried);
}

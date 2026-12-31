using Dapper;
using Npgsql;
using ShipLean.Application.Features.Retros.Insights;
using ShipLean.Application.Features.Retros.Rules;
using ShipLean.Application.Features.Retros.Store;
using ShipLean.Application.Sprints;
using ShipLean.Core;
using ShipLean.Contracts.Retros;

namespace ShipLean.Application.Features.Retros.Search;

// The themes of a project that recur, by the same rule as the sprint view and Insights: the series is every ended sprint plus the
// current one, oldest first, or, without sprints (sprints null), Insights' weeks; only tone-bad themes can recur; a theme with a
// helped fix (any closed action on it, project-wide) does not.
internal static class RetroRecurringThemes
{
    public static async Task<IReadOnlySet<Guid>> LoadAsync(NpgsqlConnection connection, Guid projectId, IReadOnlyList<SearchSprint>? sprints, IReadOnlyList<SearchTheme> themes, DateOnly today, CancellationToken cancellationToken)
    {
        var bad = themes.Where(theme => theme.Tone == RetroTone.Bad).ToDictionary(theme => theme.Id, theme => theme.Tone);
        if (bad.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var weeks = sprints is null;
        var mentions = (await connection.QueryAsync<MentionRow>(new CommandDefinition(RetroSearchSql.Mentions, new { projectId, weeks }, cancellationToken: cancellationToken))).ToList();
        var closed = (await connection.QueryAsync<ClosedRow>(new CommandDefinition(RetroSearchSql.ClosedActions, new { projectId }, cancellationToken: cancellationToken))).ToList();
        var completions = (await RetroSprintFacts.CompletionsAsync(connection, [.. closed.Select(row => row.ItemId)], cancellationToken)).ToDictionary(completion => completion.ItemId);
        var closedActions = closed.Where(row => completions.ContainsKey(row.ItemId)).Select(row => new RetroSeriesClosed(row.ItemId, row.ThemeId, completions[row.ItemId].CompletedAt)).ToList();

        var series = sprints is null
            ? RetroWeeks.Series([.. mentions.Select(row => row.CreatedAt)], closedActions, RetroWeeks.Short, today)
            : sprints
                .Where(sprint => sprint.Phase is SprintPhase.Past or SprintPhase.Current)
                .OrderBy(sprint => sprint.Phase == SprintPhase.Current)
                .Select(sprint => new RetroSeriesSprint(sprint.Id, sprint.Start, sprint.End, sprint.Phase == SprintPhase.Past))
                .ToList();
        var points = mentions
            .Where(row => row.ThemeId is { } themeId && bad.ContainsKey(themeId))
            .Select(row => (row.ThemeId!.Value, weeks ? RetroWeeks.SlotOf(row.CreatedAt) : row.SprintId!.Value, Enum.Parse<RetroCategory>(row.Category, ignoreCase: true)));
        var recurrence = weeks ? RetroRecurrence.Weeks : RetroRecurrence.Sprints;

        return RetroThemeSeries.Build(series, points, bad, closedActions, new HashSet<Guid>(), recurrence).Where(entry => entry.Value.IsRecurring).Select(entry => entry.Key).ToHashSet();
    }

    private sealed record MentionRow(Guid? ThemeId, Guid? SprintId, string Category, DateTime CreatedAt);

    private sealed record ClosedRow(Guid ItemId, Guid ThemeId);
}

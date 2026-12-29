using Dapper;
using Npgsql;
using ShipLean.Application.Features.Backlog.Shared;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.Backlog.Levels;
using ShipLean.Contracts.Boards;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Reads.Tree;

namespace ShipLean.Application.Features.Backlog.Levels;

// The Features or Epics backlog over the tree reads: one stack read of the level carries the filter and includeCompleted, and one
// roll-up read gives every row's counts (story-level items and nested Features at any depth, closed ones included). Tag colours are
// the level's own board's. Tree mode (Features only) lays the same Features out under their Epics and parent Features (LevelBacklogTree).
public sealed class LevelBacklogReads(IWorkTreeReads reads, IBoardSettingsStore boards, BacklogTriage triage, BacklogRowExtras extras, ITokenEstimates estimates, NpgsqlDataSource dataSource) : ILevelBacklogReads
{
    public async Task<BacklogViewDto> GetAsync(Guid projectId, BoardLevel level, BacklogMode mode, string? filter, bool includeCompleted, CancellationToken cancellationToken = default)
    {
        var stackLevel = level switch
        {
            BoardLevel.Features => StackLevel.Feature,
            BoardLevel.Epics => StackLevel.Epic,
            _ => throw ApiException.Validation("The level must be features or epics."),
        };
        if (mode == BacklogMode.Planning || (mode == BacklogMode.Tree && level != BoardLevel.Features))
        {
            throw ApiException.Validation("The Features backlog takes list or tree mode, the Epics backlog list mode.", "mode");
        }
        var criteria = BacklogFilter.Parse(filter);
        var waiting = await triage.ReadAsync(projectId, [DbType(stackLevel)], criteria, cancellationToken);
        var read = waiting.Visible(await reads.StackAsync(projectId, stackLevel, criteria, includeCompleted, cancellationToken));
        var whole = criteria is null ? read : waiting.Visible(await reads.StackAsync(projectId, stackLevel, null, includeCompleted, cancellationToken));
        var rank = whole.Select((item, index) => (item.Id, Rank: index + 1)).ToDictionary(x => x.Id, x => x.Rank);
        // An item that closed or went between the two reads has no rank in the whole read: it is left out.
        var items = read.Where(item => rank.ContainsKey(item.Id)).ToList();
        var factory = new BacklogRows(await TagColoursAsync(projectId, level, cancellationToken));

        if (mode == BacklogMode.Tree)
        {
            // Not hidden by triage: a hidden Triage Feature stays the group header (a Group row showing its state) of a visible Feature under it.
            var epics = await reads.StackAsync(projectId, StackLevel.Epic, null, true, cancellationToken);
            var features = await reads.StackAsync(projectId, StackLevel.Feature, null, true, cancellationToken);
            var layout = LevelBacklogTree.Layout(items, epics, features);
            var treeRollups = await RollupsAsync(projectId, [.. layout.Where(x => x.Row is not null).Select(x => x.Row!.Id)], cancellationToken);
            var treeRows = layout.Select(x =>
            {
                if (x.Row is null)
                {
                    return LevelBacklogTree.NoParent(layout);
                }
                var own = treeRollups[x.Row.Id];
                return x.Matches
                    ? factory.LevelItem(x.Row, x.Depth, rank[x.Row.Id], Shown(own), ChildPoints(own))
                    : factory.Group(x.Row, x.Depth, Shown(own), ChildPoints(own));
            }).ToList();
            // The Features under No parent: all of them, whatever the view's filter and includeCompleted leave out.
            var noParent = treeRows.Any(r => r.Kind == BacklogRowKind.NoParentGroup) && await estimates.UnitAsync(projectId, cancellationToken) == EstimateUnit.Tokens
                ? await NoParentFeaturesAsync(projectId, epics, features, cancellationToken)
                : [];
            var shownRows = await InTokensAsync(projectId, treeRows, noParent, cancellationToken);
            return await extras.ApplyAsync(new BacklogViewDto(projectId, level, BacklogMode.Tree, items.Count, shownRows, [], factory.TagColours, null, null, waiting.Count, waiting.StateIds), cancellationToken);
        }

        var rollups = await RollupsAsync(projectId, [.. items.Select(i => i.Id)], cancellationToken);
        var rows = items.Select(item => factory.LevelItem(item, 0, rank[item.Id], Shown(rollups[item.Id]), ChildPoints(rollups[item.Id]))).ToList();
        var listed = await InTokensAsync(projectId, rows, [], cancellationToken);
        return await extras.ApplyAsync(new BacklogViewDto(projectId, level, BacklogMode.List, listed.Count, listed, [], factory.TagColours, null, null, waiting.Count, waiting.StateIds), cancellationToken);
    }

    // One ask for every row and every Feature the No parent row adds up (none of them outside the tree).
    private async Task<IReadOnlyList<BacklogRowDto>> InTokensAsync(
        Guid projectId, IReadOnlyList<BacklogRowDto> rows, IReadOnlyList<StackRowDto> noParent, CancellationToken cancellationToken)
    {
        var shown = rows.Where(r => r.Kind != BacklogRowKind.NoParentGroup).Select(r => r.Id);
        var tokens = await estimates.ForAsync(projectId, [.. shown.Concat(noParent.Select(f => f.Id)).Distinct()], cancellationToken);
        if (tokens is null)
        {
            return rows;
        }
        var parentOf = noParent.Count == 0 ? [] : await FeatureParentsAsync(projectId, cancellationToken);
        var group = noParent.Select(f => (f.Id, Tokens: tokens[f.Id])).ToList();
        // Features nest: one under another of the group is already in that one's numbers (D21).
        var total = TokenTotals.Total(group, id => parentOf.TryGetValue(id, out var parent) ? parent : null);
        var withNoParent = new Dictionary<Guid, TokenEstimateDto>(tokens) { [Guid.Empty] = BacklogRows.NoParentTokens([.. group.Select(f => f.Tokens)], total) };
        return BacklogRows.InTokens(rows, withNoParent);
    }

    // The Features with no live Epic above them, the parentless ones' own nested Features included.
    private async Task<IReadOnlyList<StackRowDto>> NoParentFeaturesAsync(
        Guid projectId, IReadOnlyList<StackRowDto> epics, IReadOnlyList<StackRowDto> features, CancellationToken cancellationToken)
    {
        var byId = features.ToDictionary(f => f.Id);
        var epicIds = epics.Select(e => e.Id).ToHashSet();
        bool UnderEpic(StackRowDto feature)
        {
            var seen = new HashSet<Guid>();
            while (seen.Add(feature.Id) && feature.Parent is { } parent)
            {
                if (epicIds.Contains(parent.Id))
                {
                    return true;
                }
                if (!byId.TryGetValue(parent.Id, out var above))
                {
                    return false;
                }
                feature = above;
            }
            return false;
        }

        var visible = await triage.ReadAsync(projectId, [DbType(StackLevel.Feature)], null, cancellationToken);
        return [.. visible.Visible(features).Where(f => !UnderEpic(f))];
    }

    // Every Feature's parent, Removed and Triage ones included: they are in no group, but the Features under them still sit under the one above.
    private async Task<Dictionary<Guid, Guid>> FeatureParentsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<(Guid Id, Guid ParentId)>(new CommandDefinition(
            "SELECT id, parent_id FROM work_item WHERE project_id = @projectId AND type = 'feature' AND parent_id IS NOT NULL",
            new { projectId }, cancellationToken: cancellationToken));
        return rows.ToDictionary(r => r.Id, r => r.ParentId);
    }

    private static string DbType(StackLevel level) => level == StackLevel.Feature ? "feature" : "epic";

    private async Task<ILookup<Guid, WorkTreeRollupDto>> RollupsAsync(Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        ids.Count == 0 ? Array.Empty<WorkTreeRollupDto>().ToLookup(r => r.ParentId) : (await reads.RollupsAsync(projectId, ids, null, cancellationToken)).ToLookup(r => r.ParentId);

    // Tasks are not drawn here; the progress counts story-level items, and Epics count Features.
    private static List<RollupCountDto> Shown(IEnumerable<WorkTreeRollupDto> own) =>
        [.. own.Where(r => r.Type != WorkItemTypeId.Task).Select(RollupCountDto.From)];

    // Everything estimated under the item: story-level items, open and closed, nested Features' included. Null when none is.
    private static decimal? ChildPoints(IEnumerable<WorkTreeRollupDto> own)
    {
        var estimated = own.Where(r => WorkItemTypeRules.IsStoryLevel(r.Type) && r.TotalPoints is not null).ToList();
        return estimated.Count == 0 ? null : estimated.Sum(r => r.TotalPoints);
    }

    private async Task<IReadOnlyList<TagColourJson>> TagColoursAsync(Guid projectId, BoardLevel level, CancellationToken cancellationToken)
    {
        var board = (await boards.ListAsync(projectId, cancellationToken)).First(b => b.Level == level);
        return (await boards.GetAsync(board.Id, cancellationToken)).Settings.TagColours;
    }
}

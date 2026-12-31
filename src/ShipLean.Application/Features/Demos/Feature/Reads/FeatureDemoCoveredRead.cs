using Dapper;
using Npgsql;
using ShipLean.Application.Features.WorkItems.Reads.Tree;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// What a Feature's demo covers: the stories and bugs the Feature board counts, grouped by Feature in FeatureDemoCoverage's order. Each
// Feature under the demo's own is listed just before its items. One whose Feature is Removed is listed with the demo's own.
internal static class FeatureDemoCoveredRead
{
    private const string Sql =
        TreeSql.DescendantsCte +
        """

        SELECT w.id, w.parent_id AS parentId, w.key, w.title, w.type, w.backlog_order AS backlogOrder,
               s.id AS stateId, s.name AS stateName, s.category AS stateCategory
        FROM tree t
        JOIN work_item w ON w.id = t.id
        JOIN state s ON s.id = w.state_id
        WHERE w.type IN ('feature', 'story', 'bug')
        ORDER BY w.backlog_order, w.id
        """;

    public static async Task<IReadOnlyList<FeatureDemoCoveredDto>> ReadAsync(NpgsqlConnection connection, FeatureDemoRow feature, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync<ItemRow>(new CommandDefinition(
            Sql, new { projectId = feature.ProjectId, roots = new[] { feature.Id } }, cancellationToken: cancellationToken))).ToList();
        var features = rows.Where(r => r.Type == "feature").ToDictionary(r => r.Id);
        // The demo's own Feature is covered whatever its state.
        var coverage = FeatureDemoCoverage.Of(
            feature.Id,
            [
                new(feature.Id, null, feature.Key, feature.Title, string.Empty, false),
                .. features.Values.Select(f => new FeatureDemoCandidate(f.Id, f.ParentId, f.Key, f.Title, f.BacklogOrder, f.Category == StateCategory.Removed)),
            ]);
        string[] order = [.. coverage.Parts.Select(p => p.Key), .. coverage.Omitted.Select(o => o.Key)];
        var listed = order.ToHashSet(StringComparer.Ordinal);
        var items = rows.Where(r => r.Type != "feature" && r.Category != StateCategory.Removed).ToLookup(
            r => r.ParentId is { } parent && features.TryGetValue(parent, out var under) && listed.Contains(under.Key) ? under.Key : feature.Key);
        var byKey = features.Values.ToDictionary(f => f.Key);

        var covered = new List<FeatureDemoCoveredDto>();
        foreach (var key in order)
        {
            if (byKey.TryGetValue(key, out var under))
            {
                covered.Add(Dto(under, key));
            }

            covered.AddRange(items[key].Select(item => Dto(item, key)));
        }

        return covered;

        FeatureDemoCoveredDto Dto(ItemRow item, string featureKey) => new(
            item.Key, item.Title, Enum.Parse<WorkItemTypeId>(item.Type, ignoreCase: true), new StateRef(item.StateId, item.StateName, item.Category),
            $"/p/{feature.ProjectKey}/items/{item.Key}", featureKey);
    }

    private sealed record ItemRow(
        Guid Id, Guid? ParentId, string Key, string Title, string Type, string BacklogOrder, Guid StateId, string StateName, string StateCategory)
    {
        public StateCategory Category => Enum.Parse<StateCategory>(StateCategory, ignoreCase: true);
    }
}

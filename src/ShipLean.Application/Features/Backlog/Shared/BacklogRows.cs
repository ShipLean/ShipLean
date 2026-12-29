using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Reads.Tree;

namespace ShipLean.Application.Features.Backlog.Shared;

// Turns stack rows into backlog rows. Tag colours are the matching board's, matched ignoring case.
public sealed class BacklogRows(IReadOnlyList<TagColourJson> tagColours)
{
    public IReadOnlyList<TagColourJson> TagColours => tagColours;

    private readonly Dictionary<string, Swatch> _colours =
        tagColours.GroupBy(t => t.Tag, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Colour, StringComparer.OrdinalIgnoreCase);

    public BacklogRowDto Item(StackRowDto row, int depth, int? rank) =>
        Build(row, BacklogRowKind.Item, depth, rank, [], null, false);

    // A Feature or Epic row in a level backlog: an item row that carries its roll-ups and the sum under it (depth 0 in list mode).
    public BacklogRowDto LevelItem(StackRowDto row, int depth, int rank, IReadOnlyList<RollupCountDto> rollups, decimal? childPoints) =>
        Build(row, BacklogRowKind.Item, depth, rank, rollups, childPoints, SumExceeds(row.Points, childPoints));

    public BacklogRowDto Group(StackRowDto row, int depth, IReadOnlyList<RollupCountDto> rollups, decimal? childPoints) =>
        Build(row, BacklogRowKind.Group, depth, null, rollups, childPoints, SumExceeds(row.Points, childPoints));

    public static BacklogRowDto NoParent(IReadOnlyList<RollupCountDto> rollups, decimal? childPoints) =>
        new(BacklogRowKind.NoParentGroup, Guid.Empty, string.Empty, null, "No parent", null, null, null, childPoints, false, null, null, 0, null, [], rollups, 0, null, null, []);

    // In a token project every row, the No parent one too (under Guid.Empty), carries its tokens and no points or points warning.
    public static IReadOnlyList<BacklogRowDto> InTokens(IEnumerable<BacklogRowDto> rows, IReadOnlyDictionary<Guid, TokenEstimateDto> tokens) =>
        [.. rows.Select(row => row with { Tokens = tokens[row.Id], Points = null, ChildPoints = null, SumWarn = false })];

    // The No parent row has no item, so its estimate is made of the group under it.
    public static TokenEstimateDto NoParentTokens(IReadOnlyCollection<TokenEstimateDto> items, TokenTotalDto total) =>
        new(null, items.Any(t => t.Own is not null || t.ChildSum is not null) ? total.Total : null, total.Left, total.Unestimated, false);

    // A Feature or Epic whose children's points exceed its own by more than a quarter.
    private static bool SumExceeds(decimal? own, decimal? children) => own is > 0 && children > own * 1.25m;

    private BacklogRowDto Build(StackRowDto row, BacklogRowKind kind, int depth, int? rank, IReadOnlyList<RollupCountDto> rollups, decimal? childPoints, bool sumWarn) =>
        new(kind, row.Id, row.Key, row.Type, row.Title, row.State, row.Assignee, row.Points, childPoints, sumWarn, row.Sprint, row.Parent, depth, rank,
            [.. row.Tags.Select(tag => new CardTagDto(tag, _colours.TryGetValue(tag, out var colour) ? colour : null))], rollups, row.Revision,
            // Health, NeedsYou and BlockedBy are filled per view by BacklogRowExtras.
            null, null, []);
}

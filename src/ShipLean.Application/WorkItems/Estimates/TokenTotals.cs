using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.WorkItems.Estimates;

// The sum of a group of items in a token project (SHIP-177 contract C3): what each shows and has left, added up, and how much
// of the group has no estimate. Boards, the backlog and sprints all total through here.
public static class TokenTotals
{
    // A group in which no item sits under another.
    public static TokenTotalDto Total(IEnumerable<TokenEstimateDto> items)
    {
        var all = items.ToList();
        return new TokenTotalDto(all.Sum(t => t.Own ?? t.ChildSum ?? 0), all.Sum(t => t.Left), all.Sum(Unestimated));
    }

    // A group that may hold items under one another. None counts twice (D21): an item with any ancestor in the group is left
    // out, as that ancestor's numbers already hold it. parentOf gives an item's parent, in the group or not; null at the top.
    public static TokenTotalDto Total(IReadOnlyCollection<(Guid Id, TokenEstimateDto Tokens)> group, Func<Guid, Guid?> parentOf)
    {
        var ids = group.Select(i => i.Id).ToHashSet();
        return Total(group.Where(i => !IsUnderAnother(i.Id)).Select(i => i.Tokens));

        bool IsUnderAnother(Guid id)
        {
            var seen = new HashSet<Guid> { id };
            for (var above = parentOf(id); above is { } parent && seen.Add(parent); above = parentOf(parent))
            {
                if (ids.Contains(parent))
                {
                    return true;
                }
            }

            return false;
        }
    }

    // The items under it that have no estimate, or the item itself when nothing at all is there.
    private static int Unestimated(TokenEstimateDto tokens) => tokens switch
    {
        { Own: not null } => 0,
        { ChildSum: null, Unestimated: 0 } => 1,
        _ => tokens.Unestimated,
    };
}

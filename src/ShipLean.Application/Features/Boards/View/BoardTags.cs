using ShipLean.Contracts.Views;

namespace ShipLean.Application.Features.Boards.View;

// The tags on a board's cards. Case is ignored and a card counts once for a tag. Name is the spelling most cards use, then the first in
// ordinal order. Ordered by count, high to low, then by name.
public static class BoardTags
{
    // A card's tags as the count and the filter read them: trimmed, without blanks, each spelling once. Not what the card shows or what is stored.
    public static IReadOnlyList<string> Of(BoardCardRow card)
        => [.. card.TagNames.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct(StringComparer.Ordinal)];

    public static (IReadOnlyList<BoardTagDto> Tags, int UntaggedCount) Count(IReadOnlyList<BoardCardRow> cards)
    {
        var perCard = cards.Select(Of).ToList();
        var tags = perCard
            .Select((names, card) => (names, card))
            .SelectMany(x => x.names.Select(name => (Name: name, x.card)))
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new BoardTagDto(
                g.GroupBy(x => x.Name, StringComparer.Ordinal).OrderByDescending(s => s.Count()).ThenBy(s => s.Key, StringComparer.Ordinal).First().Key,
                g.Select(x => x.card).Distinct().Count()))
            .OrderByDescending(t => t.Count)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return (tags, perCard.Count(names => names.Count == 0));
    }
}

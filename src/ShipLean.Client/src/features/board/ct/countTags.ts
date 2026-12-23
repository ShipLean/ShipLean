import type { BoardTagDto, BoardViewDto, CardDto } from '@shiplean/core/api/views';

/** The tags of these cards: each with the number of cards that have it, in the order of C1. */
export function countTags(cards: CardDto[]): BoardTagDto[] {
  const counts = new Map<string, BoardTagDto>();
  for (const { tags } of cards) {
    for (const { name } of tags) {
      const found = counts.get(name.toLowerCase());
      if (found) found.count += 1;
      else counts.set(name.toLowerCase(), { name, count: 1 });
    }
  }
  return [...counts.values()].sort(
    (a, b) => b.count - a.count || a.name.toLowerCase().localeCompare(b.name.toLowerCase()),
  );
}

/** The board with `tags` and `untaggedCount` counted from the cards in its cells. */
export function withTags(view: Omit<BoardViewDto, 'tags' | 'untaggedCount'>): BoardViewDto {
  const cards = view.lanes.flatMap((lane) => lane.cells.flatMap((cell) => cell.cards));
  return {
    ...view,
    tags: countTags(cards),
    untaggedCount: cards.filter((one) => one.tags.length === 0).length,
  };
}

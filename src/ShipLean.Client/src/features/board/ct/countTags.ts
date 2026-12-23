import type { BoardTagDto, BoardViewDto, CardDto } from '@shiplean/core/api/views';

/** A board before its tags are counted from its cards. */
export type BoardWithoutTags = Omit<BoardViewDto, 'tags' | 'untaggedCount'>;

const ordinal = (a: string, b: string) => (a < b ? -1 : a > b ? 1 : 0);

/**
 * The tags of these cards (C1): upper and lower case are one tag, a card counts once for a tag, the name is the
 * spelling most of its cards use (on a tie the first in ordinal order), and the order is the count from high to
 * low, then the name ignoring case.
 */
export function countTags(cards: CardDto[]): BoardTagDto[] {
  const spellings = new Map<string, Map<string, number>>();
  for (const { tags } of cards) {
    const seen = new Set<string>();
    for (const { name } of tags) {
      const key = name.toLowerCase();
      if (seen.has(key)) continue;
      seen.add(key);
      const used = spellings.get(key) ?? new Map<string, number>();
      used.set(name, (used.get(name) ?? 0) + 1);
      spellings.set(key, used);
    }
  }
  return [...spellings.entries()]
    .map(([key, used]) => {
      const [name] = [...used.entries()].sort((a, b) => b[1] - a[1] || ordinal(a[0], b[0]))[0];
      return { key, name, count: [...used.values()].reduce((sum, n) => sum + n, 0) };
    })
    .sort((a, b) => b.count - a.count || ordinal(a.key, b.key))
    .map(({ name, count }) => ({ name, count }));
}

/** The board with `tags` and `untaggedCount` counted from the cards in its cells. */
export function withTags(view: BoardWithoutTags): BoardViewDto {
  const cards = view.lanes.flatMap((lane) => lane.cells.flatMap((cell) => cell.cards));
  return {
    ...view,
    tags: countTags(cards),
    untaggedCount: cards.filter((one) => one.tags.length === 0).length,
  };
}

import { describe, expect, it } from 'vitest';
import { filteredByTags, taggedFeatures } from './taggedBoard';

const keys = (view: ReturnType<typeof taggedFeatures>) =>
  view.lanes.flatMap((lane) => lane.cells.flatMap((cell) => cell.cards.map((card) => card.key)));

describe('taggedFeatures', () => {
  it('has 16 Features in the planned columns, and tags and untaggedCount equal a count of its cards', () => {
    const view = taggedFeatures();
    const cards = view.lanes.flatMap((lane) => lane.cells.flatMap((cell) => cell.cards));
    expect(view.columns.map((column) => [column.name, column.count])).toEqual([
      ['New', 7],
      ['Active', 5],
      ['Resolved', 0],
      ['Parked', 0],
      ['Closed', 4],
    ]);
    expect(cards).toHaveLength(16);
    const counted = new Map<string, number>();
    for (const card of cards) {
      for (const tag of card.tags) {
        counted.set(tag.name.toLowerCase(), (counted.get(tag.name.toLowerCase()) ?? 0) + 1);
      }
    }
    expect(view.tags).toHaveLength(25);
    expect(view.tags.map((tag) => [tag.name.toLowerCase(), tag.count])).toEqual(
      [...counted].sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0])),
    );
    expect(view.tags.slice(0, 4)).toEqual([
      { name: 'design', count: 5 },
      { name: 'mobile', count: 4 },
      { name: 'mcp', count: 2 },
      { name: 'voice', count: 2 },
    ]);
    expect(view.tags.filter((tag) => tag.name.startsWith('branch:'))).toHaveLength(7);
    expect(view.tags.map((tag) => tag.name)).toContain('branch:feat/1626-mobile-design-gaps');
    expect(view.untaggedCount).toBe(cards.filter((card) => card.tags.length === 0).length);
    expect(view.untaggedCount).toBe(3);
  });
});

describe('filteredByTags', () => {
  const base = taggedFeatures();
  const run = (query: string) => filteredByTags(base, new URLSearchParams(query));

  it('leaves the board as it is without a tag parameter', () => {
    expect(run('')).toBe(base);
  });

  it('shows cards with any tag, ignoring case, and counts hidden cards per column', () => {
    const view = run('tag=MCP&tag=voice');
    expect(keys(view)).toHaveLength(4);
    expect(view.columns.map((column) => column.hiddenCount)).toEqual([5, 3, 0, 0, 4]);
    expect(view.columns.reduce((sum, column) => sum + column.hiddenCount, 0)).toBe(12);
    expect(view.tags).toBe(base.tags);
  });

  it('shows only cards with every tag for match=all, and ignores untagged', () => {
    expect(keys(run('tag=design&tag=mobile&match=all&untagged=true'))).toHaveLength(3);
  });

  it('shows untagged cards alone, and with tags under any', () => {
    expect(keys(run('untagged=true'))).toHaveLength(3);
    expect(keys(run('tag=voice&untagged=true'))).toHaveLength(5);
  });
});

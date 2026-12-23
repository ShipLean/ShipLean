import type { CardFieldSettingJson } from '@shiplean/core/api/persisted';
import type { BoardColumnDto, BoardTagDto, BoardViewDto, CardDto } from '@shiplean/core/api/views';
import { card, cell, column, lane, SETTINGS, storiesBoard } from './fixtures';

type Category = 'proposed' | 'inProgress' | 'completed';

// One state per column, named like the column, as on a board whose columns map one state each.
const STATES: { id: string; name: string; category: Category; count: number }[] = [
  { id: 'new', name: 'New', category: 'proposed', count: 7 },
  { id: 'active', name: 'Active', category: 'inProgress', count: 5 },
  { id: 'resolved', name: 'Resolved', category: 'inProgress', count: 0 },
  { id: 'parked', name: 'Parked', category: 'inProgress', count: 0 },
  { id: 'closed', name: 'Closed', category: 'completed', count: 4 },
];

const TITLES = [
  'Saved filters',
  'Offline reading',
  'Voice notes',
  'Release checklist',
  'Billing page',
  'Share a board',
  'Import from a file',
  'Quiet hours',
  'Agent sign-in',
  'Weekly digest',
  'Search tips',
  'Export to PDF',
  'Dark mode contrast',
  'Keyboard shortcuts',
  'Archive old sprints',
  'Team calendar',
];

// The tags of each card, in card order. design 5, mobile 4, mcp 2, voice 2, fourteen with one card each and
// seven `branch:` tags with one card each; the cards at 4, 9 and 14 have none. 25 tags in all.
const TAGS: string[][] = [
  ['design', 'mobile', 'branch:feat/1626-mobile-design-gaps', 'search'],
  ['design', 'mobile', 'branch:feat/1701-quiet-hours', 'notifications'],
  ['design', 'mcp', 'branch:fix/1688-agent-token', 'auth'],
  ['design', 'voice', 'branch:feat/1654-voice-notes', 'audio'],
  [],
  ['design', 'mobile', 'branch:feat/1712-share-links', 'sharing'],
  ['mobile', 'branch:feat/1699-offline-cache', 'offline'],
  ['mcp', 'branch:chore/1720-release-checklist', 'release'],
  ['voice', 'billing'],
  [],
  ['reports'],
  ['export'],
  ['accessibility', 'keyboard'],
  ['archive'],
  [],
  ['digest'],
];

const FEATURE_FIELDS: CardFieldSettingJson = {
  type: 'feature',
  showKey: true,
  showAssignee: true,
  showTags: true,
  showPoints: true,
  showEmptyFields: false,
  extraFields: [],
};

/** The tags of these cards: each with the number of cards that have it, in the order of C1. */
function countTags(cards: CardDto[]): BoardTagDto[] {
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

/**
 * A Features board with 16 Features in New 7, Active 5, Resolved 0, Parked 0 and Closed 4, one state per column.
 * 25 tags: design 5, mobile 4, mcp 2, voice 2, fourteen on one card each, seven `branch:` tags on one card each;
 * 3 cards have none.
 */
export function taggedFeatures(): BoardViewDto {
  const columns: BoardColumnDto[] = STATES.map((state) =>
    column({
      id: `col-${state.id}`,
      name: state.name,
      count: state.count,
      states: [
        {
          type: 'feature',
          state: { id: `s-${state.id}`, name: state.name, category: state.category },
        },
      ],
    }),
  );
  let index = 0;
  const cells = STATES.map((state) =>
    cell(
      `col-${state.id}`,
      Array.from({ length: state.count }, () => {
        const at = index;
        index += 1;
        return card({
          key: `SHIP-${200 + at}`,
          title: TITLES[at],
          type: { id: 'feature', name: 'Feature' },
          state: { id: `s-${state.id}`, name: state.name, category: state.category },
          points: null,
          tags: TAGS[at].map((name) => ({ name, colour: null })),
        });
      }),
    ),
  );
  const cards = cells.flatMap((one) => one.cards);
  return storiesBoard({
    level: 'features',
    openCount: 12,
    openPoints: 0,
    columns,
    lanes: [lane({ id: 'lane-default', name: 'Default lane', cardCount: cards.length, cells })],
    cardFields: [...SETTINGS.cardFields, FEATURE_FIELDS],
    tags: countTags(cards),
    untaggedCount: cards.filter((one) => one.tags.length === 0).length,
  });
}

/**
 * What the server answers for ?tag=…&untagged=true&match=… (C2): the Features that do not match leave the cells; the
 * counts and the board's tags stay, and each column counts its own hidden cards. No tag parameter, no change.
 */
export function filteredByTags(base: BoardViewDto, search: URLSearchParams): BoardViewDto {
  const wanted = search.getAll('tag').filter((name) => name.trim() !== '');
  const untagged = search.get('untagged') === 'true';
  if (wanted.length === 0 && !untagged) return base;
  const all = search.get('match')?.toLowerCase() === 'all';
  const lower = wanted.map((name) => name.toLowerCase());
  const shows = (one: CardDto) => {
    const have = new Set(one.tags.map((tag) => tag.name.toLowerCase()));
    if (wanted.length === 0) return have.size === 0;
    if (all) return lower.every((name) => have.has(name));
    return lower.some((name) => have.has(name)) || (untagged && have.size === 0);
  };
  const hidden = new Map<string, number>();
  const lanes = base.lanes.map((one) => ({
    ...one,
    cells: one.cells.map((each) => {
      const cards = each.cards.filter(shows);
      hidden.set(
        each.columnId,
        (hidden.get(each.columnId) ?? 0) + each.cards.length - cards.length,
      );
      return { ...each, cards };
    }),
  }));
  return {
    ...base,
    lanes,
    columns: base.columns.map((one) => ({ ...one, hiddenCount: hidden.get(one.id) ?? 0 })),
  };
}

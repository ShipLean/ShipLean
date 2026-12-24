import type { BoardTagDto } from '@shiplean/core/api/views';

export interface TagRow {
  name: string;
  count: number;
  picked: boolean;
}

export interface TagGroup {
  /** The text before the first colon. */
  prefix: string;
  rows: TagRow[];
  /** Opens by itself while the text finds a tag in it or one of its tags is picked. */
  open: boolean;
}

export interface TagRows {
  loose: TagRow[];
  groups: TagGroup[];
  /** Whether any tag matches the text. */
  found: boolean;
}

const prefixOf = (name: string): string | null => {
  const at = name.indexOf(':');
  return at > 0 ? name.slice(0, at) : null;
};

/**
 * The menu's rows from the board's tags (already in the server's order): those without a prefix first, then a group
 * for each prefix before a colon. A picked tag no card has any more is listed last, ticked, with 0. The text keeps
 * the tags whose name has it in it, ignoring case.
 */
export function tagRows(tags: BoardTagDto[], picked: string[], find: string): TagRows {
  const pickedKeys = new Set(picked.map((name) => name.toLowerCase()));
  const known = new Set(tags.map((tag) => tag.name.toLowerCase()));
  const all: TagRow[] = [
    ...tags.map((tag) => ({
      name: tag.name,
      count: tag.count,
      picked: pickedKeys.has(tag.name.toLowerCase()),
    })),
    ...picked
      .filter((name) => !known.has(name.toLowerCase()))
      .map((name) => ({ name, count: 0, picked: true })),
  ];
  const text = find.trim().toLowerCase();
  const kept = all.filter((row) => row.name.toLowerCase().includes(text));
  // Upper and lower case are one group, named by the spelling that comes first.
  const groups = new Map<string, { prefix: string; rows: TagRow[] }>();
  const loose: TagRow[] = [];
  for (const row of kept) {
    const prefix = prefixOf(row.name);
    if (prefix === null) loose.push(row);
    else {
      const key = prefix.toLowerCase();
      const group = groups.get(key) ?? { prefix, rows: [] };
      group.rows.push(row);
      groups.set(key, group);
    }
  }
  return {
    loose,
    groups: [...groups.values()].map(({ prefix, rows }) => ({
      prefix,
      rows,
      open: text !== '' || rows.some((row) => row.picked),
    })),
    found: kept.length > 0,
  };
}

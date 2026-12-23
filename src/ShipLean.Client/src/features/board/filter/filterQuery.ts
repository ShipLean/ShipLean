import type { BoardColumnDto } from '@shiplean/core/api/views';
import type { BoardFilterQuery } from '../boardApi';

/** The value that stands for "no one" (assignee, owner) or "none" (sprint, epic) in a filter. */
export const NONE = 'none';

/** How many parts of the filter are set (keyword, people, sprint, epic, health each count once; tags and No tags are one part). */
export function filterCount(filter: BoardFilterQuery): number {
  return [
    filter.q,
    filter.assignee?.length,
    filter.owner?.length,
    filter.sprint,
    filter.epic,
    filter.health,
    pickedTags(filter),
  ].filter(Boolean).length;
}

/** The cards the filter hides, over every column; they still count toward each column's WIP. */
export const hiddenCards = (columns: BoardColumnDto[]): number =>
  columns.reduce((total, column) => total + column.hiddenCount, 0);

/** The list with the id added or removed; an empty list is `undefined`, so it leaves the query. */
export function toggled(list: string[] | undefined, id: string): string[] | undefined {
  const current = list ?? [];
  const next = current.includes(id)
    ? current.filter((candidate) => candidate !== id)
    : [...current, id];
  return next.length === 0 ? undefined : next;
}

const sameTag = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();

/** Whether the filter has this tag on, ignoring case. */
export function hasTag(filter: BoardFilterQuery, name: string): boolean {
  return (filter.tag ?? []).some((picked) => sameTag(picked, name));
}

/** The filter with this tag turned on (as spelled here) or, when it is on, off. */
export function toggleTag(filter: BoardFilterQuery, name: string): BoardFilterQuery {
  const { tag, ...rest } = filter;
  const current = tag ?? [];
  const next = hasTag(filter, name)
    ? current.filter((picked) => !sameTag(picked, name))
    : [...current, name];
  return next.length === 0 ? rest : { ...rest, tag: next };
}

/**
 * The filter with No tags turned on or off. While the switch is on All it stays off: All ignores it
 * (the menu greys it out), and the two are never set together.
 */
export function toggleUntagged(filter: BoardFilterQuery): BoardFilterQuery {
  const { untagged, ...rest } = filter;
  if (untagged) return rest;
  return filter.tagMatch === 'all' ? { ...filter } : { ...rest, untagged: true };
}

/** The filter with the switch on Any or All; All drops No tags. */
export function setTagMatch(filter: BoardFilterQuery, match: 'any' | 'all'): BoardFilterQuery {
  const { tagMatch, untagged, ...rest } = filter;
  void tagMatch;
  if (match === 'any') return untagged ? { ...rest, untagged } : rest;
  return { ...rest, tagMatch: 'all' };
}

/** The filter without tags or No tags; the switch stays where it was put. */
export function clearTags(filter: BoardFilterQuery): BoardFilterQuery {
  const { tag, untagged, ...rest } = filter;
  void tag;
  void untagged;
  return rest;
}

/** How many tags are picked, plus one for No tags. */
export function pickedTags(filter: BoardFilterQuery): number {
  return (filter.tag?.length ?? 0) + (filter.untagged ? 1 : 0);
}

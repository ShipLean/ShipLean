import { FEATURE_HEALTHS } from '@shiplean/core/api/screens';
import type { Level } from '../../../routes';
import type { BoardFilterQuery } from '../boardApi';

// The filter as the query string of the board page, in the names the server uses. Every other parameter of the
// address (`item`, `settings`) is none of its business.
const FILTER_PARAMS = [
  'q',
  'assignee',
  'owner',
  'sprint',
  'epic',
  'health',
  'tag',
  'untagged',
  'match',
] as const;

const filled = (values: string[]): string[] => values.filter((value) => value.trim() !== '');

const isHealth = (value: string): value is NonNullable<BoardFilterQuery['health']> =>
  value === 'none' || (FEATURE_HEALTHS as readonly string[]).includes(value);

/**
 * The filter the address holds, for this level's board. What the level has no control for, a sprint while sprints are
 * off, an unknown health, blank values, and No tags beside All are left out.
 */
export function readFilter(
  params: URLSearchParams,
  level: Level,
  sprintsOn = true,
): BoardFilterQuery {
  const filter: BoardFilterQuery = {};
  const one = (name: string) => filled(params.getAll(name)).at(0);
  const many = (name: string) => {
    const values = filled(params.getAll(name));
    return values.length === 0 ? undefined : values;
  };
  // Upper and lower case are one tag and the server matches trimmed names: the first spelling of each stays.
  const tags = () => {
    const seen = new Set<string>();
    const names = filled(params.getAll('tag').map((name) => name.trim())).filter((name) => {
      const key = name.toLowerCase();
      return !seen.has(key) && seen.add(key);
    });
    return names.length === 0 ? undefined : names;
  };
  const q = one('q')?.trim();
  if (q) filter.q = q;
  const assignee = level === 'stories' ? many('assignee') : undefined;
  if (assignee) filter.assignee = assignee;
  const owner = level === 'stories' ? undefined : many('owner');
  if (owner) filter.owner = owner;
  const sprint = level === 'stories' && sprintsOn ? one('sprint') : undefined;
  if (sprint) filter.sprint = sprint;
  const epic = level === 'features' ? one('epic') : undefined;
  if (epic) filter.epic = epic;
  const health = level === 'features' ? one('health') : undefined;
  if (health !== undefined && isHealth(health)) filter.health = health;
  const tag = tags();
  if (tag) filter.tag = tag;
  const all = params.get('match')?.toLowerCase() === 'all';
  if (all) filter.tagMatch = 'all';
  if (!all && params.get('untagged') === 'true') filter.untagged = true;
  return filter;
}

/** The parameters with the filter's replaced by this filter and every other one kept; the input is not changed. */
export function writeFilter(params: URLSearchParams, filter: BoardFilterQuery): URLSearchParams {
  const next = new URLSearchParams(params);
  for (const name of FILTER_PARAMS) next.delete(name);
  if (filter.q) next.set('q', filter.q);
  for (const id of filter.assignee ?? []) next.append('assignee', id);
  for (const id of filter.owner ?? []) next.append('owner', id);
  if (filter.sprint) next.set('sprint', filter.sprint);
  if (filter.epic) next.set('epic', filter.epic);
  if (filter.health) next.set('health', filter.health);
  for (const name of filter.tag ?? []) next.append('tag', name);
  if (filter.untagged) next.set('untagged', 'true');
  if (filter.tagMatch === 'all') next.set('match', 'all');
  return next;
}

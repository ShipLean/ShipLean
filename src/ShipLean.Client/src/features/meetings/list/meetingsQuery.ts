import type { MeetingFilter } from '@shiplean/core/api/meetings';

// The filters the address holds: ?words&from&to&attendee&unlinked. `from` and `to` are the days as picked (YYYY-MM-DD); the
// request carries them as UTC instants, the whole of each day.
export interface MeetingsQuery {
  words?: string;
  from?: string;
  to?: string;
  attendee?: string;
  unlinked?: boolean;
}

const DAY = /^\d{4}-\d{2}-\d{2}$/;
const TEXT_PARAMS = ['words', 'attendee'] as const;
const DAY_PARAMS = ['from', 'to'] as const;

export function queryOf(params: URLSearchParams): MeetingsQuery {
  const query: MeetingsQuery = {};
  for (const name of TEXT_PARAMS) {
    const value = params.get(name);
    if (value) query[name] = value;
  }
  for (const name of DAY_PARAMS) {
    const value = params.get(name);
    if (value && DAY.test(value)) query[name] = value;
  }
  if (params.get('unlinked') === 'true') query.unlinked = true;
  return query;
}

export function paramsOf(query: MeetingsQuery, rest: URLSearchParams): URLSearchParams {
  const params = new URLSearchParams(rest);
  for (const name of [...TEXT_PARAMS, ...DAY_PARAMS, 'unlinked']) params.delete(name);
  for (const name of [...TEXT_PARAMS, ...DAY_PARAMS]) {
    const value = query[name];
    if (value) params.set(name, value);
  }
  if (query.unlinked) params.set('unlinked', 'true');
  return params;
}

export function filterOf(query: MeetingsQuery): MeetingFilter {
  const filter: MeetingFilter = {};
  if (query.words) filter.words = query.words;
  if (query.attendee) filter.attendee = query.attendee;
  if (query.from) filter.from = `${query.from}T00:00:00Z`;
  if (query.to) filter.to = `${query.to}T23:59:59Z`;
  if (query.unlinked) filter.unlinked = true;
  return filter;
}

export function isFiltered(query: MeetingsQuery): boolean {
  return Object.keys(query).length > 0;
}

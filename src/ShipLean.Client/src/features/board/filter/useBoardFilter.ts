import { useCallback, useEffect, useMemo } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import type { Level } from '../../../routes';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import type { BoardFilterQuery } from '../boardApi';
import { readFilter, writeFilter } from './filterAddress';

/**
 * The board's filter, kept in the page's address. A change replaces the history entry (Back leaves the board) and
 * keeps its `state`: an open item's modal counts its depth there. Other parameters of the address stay. While sprints
 * are off, a sprint in the Stories board's address is taken out of it.
 */
export function useBoardFilter(
  level: Level,
): readonly [BoardFilterQuery, (filter: BoardFilterQuery) => void] {
  const { pathname, search, state } = useLocation();
  const navigate = useNavigate();
  const sprintsOn = useSprintsEnabled();
  const filter = useMemo(
    () => readFilter(new URLSearchParams(search), level, sprintsOn),
    [search, level, sprintsOn],
  );
  useEffect(() => {
    const rest = new URLSearchParams(search);
    if (sprintsOn || level !== 'stories' || !rest.has('sprint')) return;
    rest.delete('sprint');
    const query = rest.toString();
    void navigate({ pathname, search: query === '' ? '' : `?${query}` }, { replace: true, state });
  }, [level, navigate, pathname, search, sprintsOn, state]);
  const setFilter = useCallback(
    (next: BoardFilterQuery) => {
      const rest = writeFilter(new URLSearchParams(search), next).toString();
      // flushSync: the router applies a navigation in a transition, so a second change in the same tick would start
      // from the address the first one left and lose it. Flushing puts each change in the address before the next.
      void navigate(
        { pathname, search: rest === '' ? '' : `?${rest}` },
        { replace: true, state, flushSync: true },
      );
    },
    [navigate, pathname, search, state],
  );
  return [filter, setFilter] as const;
}

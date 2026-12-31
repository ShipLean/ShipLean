import { useCallback, useEffect, useMemo } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import type { Level } from '../../../routes';
import { useShellProject } from '../../shell/useShellProject';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import type { BoardFilterQuery } from '../boardApi';
import { readFilter, writeFilter } from './filterAddress';

/**
 * The board's filter, kept in the page's address. A change replaces the history entry (Back leaves the board) and
 * keeps its `state`: an open item's modal counts its depth there. Other parameters of the address stay. While sprints
 * are off, the filter leaves a sprint out; the address loses it only once the loaded project list says they are off.
 */
export function useBoardFilter(
  level: Level,
): readonly [BoardFilterQuery, (filter: BoardFilterQuery) => void] {
  const { pathname, search, state } = useLocation();
  const navigate = useNavigate();
  const sprintsOn = useSprintsEnabled();
  const listedOff = useShellProject().project?.sprintsEnabled === false;
  const filter = useMemo(
    () => readFilter(new URLSearchParams(search), level, sprintsOn),
    [search, level, sprintsOn],
  );
  useEffect(() => {
    const rest = new URLSearchParams(search);
    if (!listedOff || level !== 'stories' || !rest.has('sprint')) return;
    rest.delete('sprint');
    const query = rest.toString();
    void navigate({ pathname, search: query === '' ? '' : `?${query}` }, { replace: true, state });
  }, [level, listedOff, navigate, pathname, search, state]);
  const setFilter = useCallback(
    (next: BoardFilterQuery) => {
      const params = new URLSearchParams(search);
      // A sprint left out only because of what the browser remembers stays in the address.
      const held = !sprintsOn && !listedOff && level === 'stories' ? params.get('sprint') : null;
      const rest = writeFilter(params, held ? { ...next, sprint: held } : next).toString();
      // flushSync: the router applies a navigation in a transition, so a second change in the same tick would start
      // from the address the first one left and lose it. Flushing puts each change in the address before the next.
      void navigate(
        { pathname, search: rest === '' ? '' : `?${rest}` },
        { replace: true, state, flushSync: true },
      );
    },
    [level, listedOff, navigate, pathname, search, sprintsOn, state],
  );
  return [filter, setFilter] as const;
}

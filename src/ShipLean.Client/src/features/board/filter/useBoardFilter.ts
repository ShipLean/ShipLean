import { useCallback, useMemo } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import type { Level } from '../../../routes';
import type { BoardFilterQuery } from '../boardApi';
import { readFilter, writeFilter } from './filterAddress';

/**
 * The board's filter, kept in the page's address. A change replaces the history entry (Back leaves the board) and
 * keeps its `state`: an open item's modal counts its depth there. Other parameters of the address stay.
 */
export function useBoardFilter(
  level: Level,
): readonly [BoardFilterQuery, (filter: BoardFilterQuery) => void] {
  const { pathname, search, state } = useLocation();
  const navigate = useNavigate();
  const filter = useMemo(() => readFilter(new URLSearchParams(search), level), [search, level]);
  const setFilter = useCallback(
    (next: BoardFilterQuery) => {
      const rest = writeFilter(new URLSearchParams(search), next).toString();
      void navigate({ pathname, search: rest === '' ? '' : `?${rest}` }, { replace: true, state });
    },
    [navigate, pathname, search, state],
  );
  return [filter, setFilter] as const;
}

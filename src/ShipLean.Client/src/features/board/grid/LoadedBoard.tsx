import { useState } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { Level } from '../../../routes';
import { ChildList } from '../children/ChildList';
import { ChildListContext, type ChildListHost } from '../children/ChildListContext';
import { useChildList } from '../children/useChildList';
import { useBoard } from '../boardApi';
import { NoMatch } from '../filter/NoMatch';
import { useBoardFilter } from '../filter/useBoardFilter';
import { filterCount, hiddenCards } from '../filter/filterQuery';
import { useTagClick } from '../tags/useTagClick';
import { useCardDensity, useTagDisplay } from '../lanes/boardPreferences';
import { boardTestIds as ids } from '../testIds';
import { BoardGrid } from './BoardGrid';
import type { BoardContext } from './boardContext';
import { BoardToolbar } from './BoardToolbar';
import { useTeammateMoves } from '../realtime/useTeammateMoves';
import { useTouchShell } from '../../../touch/useTouchShell';

// One board over GET /api/boards/{id}: the toolbar and the grid. The filter and the cursors of the Done cells
// the user expanded are kept here and sent back as `older`, so those cells stay expanded across refetches.
export function LoadedBoard({
  project,
  level,
  boardId,
}: {
  project: ProjectDto;
  level: Level;
  boardId: string;
}) {
  const { compact, setCompact } = useCardDensity(boardId);
  const tagDisplay = useTagDisplay(boardId);
  const [filter, setFilter] = useBoardFilter(level);
  const [filterOpen, setFilterOpen] = useState(false);
  const onTagClick = useTagClick({
    projectId: project.id,
    level,
    filter,
    onFilter: setFilter,
    onOpenFilter: () => setFilterOpen(true),
  });
  const [older, setOlder] = useState<string[]>([]);
  const { view, settingsChanges } = useBoard(project.id, boardId, { ...filter, older });
  const flashing = useTeammateMoves(project.id, view.data);
  const childList = useChildList();
  const { touch } = useTouchShell();

  if (view.data === undefined) {
    return view.isError ? (
      <div data-testid={ids.loadFailed} role="alert" className="p-4 text-alert">
        The board could not be loaded.
        {filterCount(filter) > 0 ? (
          <button
            type="button"
            data-testid={ids.loadFailedClear}
            className="btn-ghost ml-3 touch:min-h-(--touch-target)"
            onClick={() => setFilter({})}
          >
            Clear filter
          </button>
        ) : null}
      </div>
    ) : (
      <div data-testid={ids.loading} className="p-4 text-ink-muted">
        Loading the board…
      </div>
    );
  }
  const board = view.data;
  const visible =
    board.columns.reduce((total, column) => total + column.count, 0) - hiddenCards(board.columns);
  const context: BoardContext = {
    projectId: project.id,
    projectKey: project.key,
    boardId,
    level,
    compact,
    settings: board,
    flashing,
    tags: {
      shown: tagDisplay.shown,
      picked: new Set((filter.tag ?? []).map((name) => name.toLowerCase())),
      onClick: onTagClick,
    },
    onRollupClick: childList.openFor,
    onExpand: (cursor) =>
      setOlder((cursors) => (cursors.includes(cursor) ? cursors : [...cursors, cursor])),
  };
  // At touch widths the card draws its open list inside itself (ChildListInline); on desktop it floats under the roll-up.
  const childListHost: ChildListHost = {
    open: childList.open,
    projectId: project.id,
    projectKey: project.key,
    boardId,
    level,
    close: childList.close,
  };
  const boardView = (
    <div data-testid={ids.view} data-level={level} className="flex min-h-0 flex-1 flex-col">
      <BoardToolbar
        view={board}
        projectId={project.id}
        projectKey={project.key}
        boardId={boardId}
        level={level}
        compact={compact}
        onCompact={setCompact}
        filter={filter}
        onFilter={setFilter}
        filterOpen={filterOpen}
        onFilterOpen={setFilterOpen}
      />
      {/* At touch the document scrolls, and the column pager bleeds to the screen edges (K5), so nothing here clips. */}
      <div className="min-h-0 flex-1 overflow-auto bg-canvas touch:overflow-visible">
        <BoardGrid view={board} context={context} headerFlashes={settingsChanges} />
        {filterCount(filter) > 0 && visible === 0 ? (
          <NoMatch level={level} onClear={() => setFilter({})} />
        ) : null}
      </div>
      {childList.open && !touch ? (
        <ChildList
          key={`${childList.open.itemId}:${childList.open.type}`}
          open={childList.open}
          projectId={project.id}
          projectKey={project.key}
          boardId={boardId}
          level={level}
          onClose={childList.close}
        />
      ) : null}
    </div>
  );
  return <ChildListContext.Provider value={childListHost}>{boardView}</ChildListContext.Provider>;
}

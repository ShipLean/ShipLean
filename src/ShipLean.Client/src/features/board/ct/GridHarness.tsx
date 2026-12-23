import { useState } from 'react';
import type { BoardViewDto } from '@shiplean/core/api/views';
import type { Level } from '../../../routes';
import { BoardGrid } from '../grid/BoardGrid';
import type { BoardContext } from '../grid/boardContext';
import { BOARD_ID, PROJECT } from './fixtures';

// The grid with a context of its own and a counter of the cursors it was asked to expand (CT only).
export function GridHarness({
  view,
  compact = false,
  flashes = 0,
  level = 'stories',
  flashing = [],
  tags,
}: {
  view: BoardViewDto;
  compact?: boolean;
  flashes?: number;
  level?: Level;
  /** Ids of the cards flashing. */
  flashing?: string[];
  /** Display tags, the picked tags (a list: a Set does not survive `mount`) and the click on a tag; by default never chosen, none picked, plain text. */
  tags?: { shown?: boolean | null; picked?: string[]; onClick?: (name: string) => void };
}) {
  const [expanded, setExpanded] = useState<string[]>([]);
  const context: BoardContext = {
    projectId: PROJECT.id,
    projectKey: PROJECT.key,
    boardId: BOARD_ID,
    level,
    compact,
    settings: view,
    flashing: new Set(flashing),
    tags: {
      shown: tags?.shown ?? null,
      picked: new Set((tags?.picked ?? []).map((name) => name.toLowerCase())),
      onClick: tags?.onClick,
    },
    onExpand: (cursor) => setExpanded((all) => [...all, cursor]),
  };
  return (
    <>
      <BoardGrid view={view} context={context} headerFlashes={flashes} />
      <output data-testid="expanded">{expanded.join(',')}</output>
    </>
  );
}

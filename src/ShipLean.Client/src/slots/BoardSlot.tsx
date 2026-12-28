import type { ProjectDto } from '@shiplean/core/api/projects';
import type { Level } from '../routes';
import { BoardView } from '../features/board/grid/BoardView';
import { pagesTestIds } from '../features/pages/testIds';

export interface BoardSlotProps {
  project: ProjectDto;
  level: Level;
}

// The negative margin takes back the page's bottom gutter, so the cards scroll to the edge of the window.
export function BoardSlot({ project, level }: BoardSlotProps) {
  return (
    <div
      data-testid={pagesTestIds.slotBoard}
      className="-mb-4 flex min-h-0 flex-1 flex-col touch:mb-0"
    >
      <BoardView project={project} level={level} />
    </div>
  );
}

import { postBoardTagFiltered } from '@shiplean/core/api/usageApi';
import type { Level } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import type { BoardFilterQuery } from '../boardApi';
import { hasTag, pickedTags, toggleTag } from '../filter/filterQuery';

/**
 * What a click on a card's tag does: turns the tag on or off in the filter, and opens the filter bar when it
 * turned one on. At touch widths a tag is too small to tap safely, so there is no click (undefined).
 * Turning on the first pick (no tag and not No tags before it) posts the tag-filtered usage event from `card`.
 */
export function useTagClick({
  projectId,
  level,
  filter,
  onFilter,
  onOpenFilter,
}: {
  projectId: string;
  level: Level;
  filter: BoardFilterQuery;
  onFilter: (filter: BoardFilterQuery) => void;
  onOpenFilter: () => void;
}): ((name: string) => void) | undefined {
  const { touch } = useTouchShell();
  if (touch) return undefined;
  return (name) => {
    const turningOn = !hasTag(filter, name);
    onFilter(toggleTag(filter, name));
    if (!turningOn) return;
    if (pickedTags(filter) === 0) {
      postBoardTagFiltered(projectId, { level, from: 'card' }).catch(() => undefined);
    }
    onOpenFilter();
  };
}

import type { Level } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import type { BoardFilterQuery } from '../boardApi';
import { hasTag, toggleTag } from '../filter/filterQuery';

/**
 * What a click on a card's tag does: turns the tag on or off in the filter, and opens the filter bar when it
 * turned one on. At touch widths a tag is too small to tap safely, so there is no click (undefined).
 * TODO: turning the first tag on posts the tag-filtered usage event from `card`.
 */
export function useTagClick({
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
    if (turningOn) onOpenFilter();
  };
}

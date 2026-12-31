import { useContext } from 'react';
import { createPortal } from 'react-dom';
import type { CriteriaJson } from '@shiplean/core/api/persisted';
import { CriteriaChips } from '../../../criteria/CriteriaChips';
import type { PickLists } from '../../../criteria/valueOptions';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { ToolbarChipsHost } from '../toolbar/touchSlots';
import { backlogTestIds as ids } from '../testIds';
import { FilterChips } from './FilterChips';
import { countedClauses } from './filterParam';

// The toolbar's filter: the Filter button (with its clause count) and the active clauses as chips, each removable.
export function FilterButton({
  criteria,
  open,
  onToggle,
  onRemoveClause,
  lists,
}: {
  criteria: CriteriaJson;
  open: boolean;
  onToggle: () => void;
  onRemoveClause: (index: number) => void;
  lists: PickLists;
}) {
  // A clause that is ignored has no chip and no count. It stays in the panel, which says why.
  const counted = countedClauses(criteria, useSprintsEnabled());
  const shown = { ...criteria, clauses: counted };
  const remove = (index: number) => onRemoveClause(criteria.clauses.indexOf(counted[index]));
  const count = counted.length;
  // Under the touch toolbar the chips go to the row below the buttons, not into the one row.
  const touchSlot = useContext(ToolbarChipsHost);
  let chips = null;
  if (count > 0) {
    if (!touchSlot) chips = <CriteriaChips value={shown} onRemove={remove} {...lists} />;
    else if (touchSlot.host)
      chips = createPortal(
        <FilterChips criteria={shown} onRemoveClause={remove} lists={lists} />,
        touchSlot.host,
      );
  }
  return (
    <>
      <button
        type="button"
        data-testid={ids.filterButton}
        aria-pressed={open}
        aria-expanded={open}
        className="btn-ghost touch:min-h-[var(--touch-target)] aria-pressed:bg-signal-soft"
        onClick={onToggle}
      >
        {count > 0 ? `Filter (${count})` : 'Filter'}
      </button>
      {chips}
    </>
  );
}

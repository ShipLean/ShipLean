import { useState } from 'react';
import type { CardDto, TaskboardRowDto } from '@shiplean/core/api/views';
import type { StateRef } from '@shiplean/core/api/refs';
import type { TaskboardScope } from '../taskboardScope';
import { taskboardTestIds as ids } from '../testIds';

const FIRST = 50;

/** The cells that grow without end: the closed ones of the No Feature board's loose tasks. */
export function drawsFirstOnly(
  scope: TaskboardScope,
  row: Pick<TaskboardRowDto, 'parent'>,
  state: StateRef,
): boolean {
  return scope.kind === 'noFeature' && row.parent === null && state.category === 'completed';
}

/**
 * The cards a cell draws. With `inCell` (every task of the cell) it draws the first 50 and any that arrived while it was on
 * screen, so a card just moved there is seen, and offers the rest. Without it, all of them.
 */
export function useFirstCards(cards: CardDto[], inCell: CardDto[] | undefined) {
  const [all, setAll] = useState(false);
  const [atFirst] = useState(() => new Set(inCell?.map((card) => card.id)));
  const drawn =
    inCell === undefined || all
      ? cards
      : cards.filter((card, index) => index < FIRST || !atFirst.has(card.id));
  const firstHidden =
    drawn.length === cards.length ? undefined : cards.find((card) => !drawn.includes(card))!.id;
  return {
    drawn,
    firstHidden,
    showAll:
      firstHidden === undefined ? null : (
        <button
          type="button"
          data-testid={ids.showAll}
          className="btn-ghost justify-self-start touch:h-[var(--touch-target)]"
          onClick={() => setAll(true)}
        >
          Show all {cards.length}
        </button>
      ),
  };
}

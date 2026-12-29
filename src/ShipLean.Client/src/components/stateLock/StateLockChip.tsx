import type { StateLockDto } from '@shiplean/core/api/workItems';
import { useId, useLayoutEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { componentTestIds } from '../testIds';
import { stateLockChipText, stateLockHeadline } from './stateLockText';

const GAP = 6;
const EDGE = 8;

/**
 * Who holds the state, as a pill with a ring that spins while the agent is busy. It never grows wider than its parent: a
 * long name is cut with an ellipsis. Hover or focus shows the tooltip, which says nothing the item page does not.
 */
export function StateLockChip({ lock }: { lock: StateLockDto }) {
  const [open, setOpen] = useState(false);
  const chip = useRef<HTMLSpanElement>(null);
  const tip = useRef<HTMLDivElement>(null);
  const id = useId();

  // Under the chip, or above it when the window has no room below; kept inside the window sideways.
  useLayoutEffect(() => {
    if (!open || !chip.current || !tip.current) return;
    const box = chip.current.getBoundingClientRect();
    const size = tip.current.getBoundingClientRect();
    const left = Math.max(EDGE, Math.min(box.left, window.innerWidth - size.width - EDGE));
    const below = box.bottom + GAP;
    const top =
      below + size.height + EDGE > window.innerHeight
        ? Math.max(EDGE, box.top - size.height - GAP)
        : below;
    tip.current.style.left = `${left}px`;
    tip.current.style.top = `${top}px`;
    tip.current.style.visibility = 'visible';
  }, [open, lock]);

  return (
    <span
      ref={chip}
      data-testid={componentTestIds.stateLockChip}
      data-phase={lock.phase}
      className="state-lock-chip"
      tabIndex={0}
      aria-describedby={open ? id : undefined}
      onMouseEnter={() => setOpen(true)}
      onMouseLeave={() => setOpen(false)}
      onFocus={() => setOpen(true)}
      onBlur={() => setOpen(false)}
      onKeyDown={(event) => {
        if (event.key !== 'Escape' || !open) return;
        event.stopPropagation();
        setOpen(false);
      }}
    >
      <span className="state-lock-ring" aria-hidden="true" />
      <span className="state-lock-chip-text">{stateLockChipText(lock)}</span>
      {open
        ? createPortal(
            <div
              ref={tip}
              id={id}
              role="tooltip"
              data-testid={componentTestIds.stateLockTip}
              className="state-lock-tip"
            >
              <p className="state-lock-tip-title">{stateLockHeadline(lock)}</p>
              <p>
                Its state is locked until the agent is done. You can still edit everything else.
              </p>
              <p className="state-lock-tip-meta">
                Started by {lock.moveLabel}, {lock.startedLabel}
              </p>
            </div>,
            document.body,
          )
        : null}
    </span>
  );
}

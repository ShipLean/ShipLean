import type { StateLockDto } from '@shiplean/core/api/workItems';
import { useEffect, useId, useLayoutEffect, useRef, useState, type PointerEvent } from 'react';
import { createPortal } from 'react-dom';
import { componentTestIds } from '../testIds';
import { stateLockChipText, stateLockHeadline } from './stateLockText';

const GAP = 6;
const EDGE = 8;
// How far a pressed pointer travels before it is a drag and not a shaky click.
const DRAG = 4;

/**
 * Who holds the state, as a pill with a ring that spins while the agent is busy. It never grows wider than its parent: a
 * long name is cut with an ellipsis. Hover or focus shows the tooltip, which says nothing the item page does not.
 */
export function StateLockChip({ lock }: { lock: StateLockDto }) {
  const [open, setOpen] = useState(false);
  const chip = useRef<HTMLSpanElement>(null);
  const tip = useRef<HTMLDivElement>(null);
  const id = useId();
  const endPress = useRef<() => void>(undefined);

  // The tooltip is fixed to the window, so it would stay behind when the chip scrolls away. Capture, because a scroll
  // does not bubble from the box that scrolls.
  useEffect(() => {
    if (!open) return;
    const close = () => setOpen(false);
    window.addEventListener('scroll', close, true);
    return () => window.removeEventListener('scroll', close, true);
  }, [open]);

  useEffect(() => () => endPress.current?.(), []);

  // A drag that starts here closes the tooltip. The window is watched: a native drag is of the card, not of the chip,
  // and takes the pointer away with a pointercancel.
  const onPointerDown = ({ clientX, clientY }: PointerEvent) => {
    endPress.current?.();
    const press = new AbortController();
    const options = { capture: true, signal: press.signal };
    const dragged = () => {
      setOpen(false);
      press.abort();
    };
    window.addEventListener(
      'pointermove',
      (move) => {
        if (Math.hypot(move.clientX - clientX, move.clientY - clientY) > DRAG) dragged();
      },
      options,
    );
    window.addEventListener('dragstart', dragged, options);
    window.addEventListener('pointercancel', dragged, options);
    window.addEventListener('pointerup', () => press.abort(), options);
    endPress.current = () => press.abort();
  };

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
      onPointerDown={onPointerDown}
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

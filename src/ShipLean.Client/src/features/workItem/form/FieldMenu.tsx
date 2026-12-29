import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Sheet } from '../../../touch/Sheet';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';

export const fieldButtonClass =
  'inline-flex h-7 min-w-24 items-center gap-2 rounded-control border border-edge bg-panel px-2 text-[length:var(--text-sm)] text-ink hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal';

// How the button looks above 900px: `control` is the bordered box (the default), `cell` a field strip value with no
// border until hover or open (work-item.html .fbtn), `icon` a 22px borderless icon with no caret (shiplean.css .ib).
// A `cell` starts 6px left of its cell's text, so its width may be 6px more than the cell's: the room each side is equal.
// At 900px and below every look is the bordered control, so the phone layout does not change.
export type FieldMenuLook = 'control' | 'cell' | 'icon';

const lookClass: Record<FieldMenuLook, string> = {
  control: fieldButtonClass,
  cell: '-ml-1.5 inline-flex h-7 max-w-[calc(100%+6px)] items-center gap-1.5 rounded-control border border-transparent bg-transparent px-1.5 text-[length:var(--text-sm)] whitespace-nowrap text-ink hover:border-edge hover:bg-panel focus-visible:outline-2 focus-visible:outline-signal aria-expanded:border-edge aria-expanded:bg-panel',
  icon: 'inline-grid size-[22px] place-items-center rounded-control border-0 bg-transparent p-0 text-[length:var(--text-xs)] text-ink-muted hover:bg-sunken hover:text-ink focus-visible:outline-2 focus-visible:outline-signal',
};

const caretClass: Record<FieldMenuLook, string> = {
  control: '',
  cell: 'text-[length:var(--text-2xs)]',
  icon: '',
};

// In the sheet every caller's rows (menu items, radio items, a StateMenu's options) are at least --touch-target high
// and read at the base size; a list that draws its own panel loses its border and shadow, as the sheet is the panel.
const sheetMenuClass =
  'grid gap-px [&_[role=listbox]]:border-0 [&_[role=listbox]]:p-0 [&_[role=listbox]]:shadow-none [&_[role=menuitem]]:min-h-[var(--touch-target)] [&_[role=menuitemradio]]:min-h-[var(--touch-target)] [&_[role=menuitemradio]]:text-[length:var(--text-base)] [&_[role=option]]:min-h-[var(--touch-target)] [&_[role=option]]:text-[length:var(--text-base)]';

// A button that opens a panel under it. Esc and a click outside close it; the panel's content gets `close`. At 900px
// and below the content opens in a bottom sheet titled with the button's label instead (SHIP-805 rule 4, C4).
export function FieldMenu({
  buttonTestId,
  buttonLabel,
  button,
  children,
  look = 'control',
  align = 'start',
}: {
  buttonTestId: string;
  buttonLabel: string;
  button: ReactNode;
  children: (close: () => void) => ReactNode;
  look?: FieldMenuLook;
  // Which edge of the button the panel opens from on a desktop; `end` keeps a menu under a small button inside its box.
  align?: 'start' | 'end';
}) {
  const { touch } = useTouchShell();
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLSpanElement>(null);
  // Kept as state, not a ref: `close` is handed to the panel while rendering.
  const [trigger, setTrigger] = useState<HTMLButtonElement | null>(null);
  useEffect(() => {
    // The sheet is portalled out of root and closes itself (scrim, Close, Esc, swipe).
    if (!open || touch) return undefined;
    const onPointer = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener('pointerdown', onPointer);
    return () => document.removeEventListener('pointerdown', onPointer);
  }, [open, touch]);
  // Above 900px the focus goes back to the button, as it would from a select; the sheet looks after its own.
  const close = () => {
    setOpen(false);
    if (!touch) trigger?.focus();
  };
  return (
    <span
      ref={root}
      className="relative inline-flex touch:min-w-0"
      onKeyDown={(event) => {
        if (event.key === 'Escape' && open) {
          event.stopPropagation();
          close();
        }
      }}
    >
      <button
        ref={setTrigger}
        type="button"
        data-testid={buttonTestId}
        aria-label={buttonLabel}
        aria-haspopup={touch ? 'dialog' : 'menu'}
        aria-expanded={open}
        data-look={look}
        className={`${touch ? fieldButtonClass : lookClass[look]} touch:h-9 touch:min-w-0 touch:flex-1 touch:text-[length:var(--text-base)]`}
        onClick={() => setOpen((was) => !was)}
      >
        {button}
        {touch || look !== 'icon' ? (
          <span
            aria-hidden="true"
            className={`text-ink-muted touch:ml-auto ${touch ? '' : caretClass[look]}`}
          >
            ▾
          </span>
        ) : null}
      </button>
      {open && !touch ? (
        <div
          data-testid={ids.menu}
          role="menu"
          className={`absolute top-full ${align === 'end' ? 'right-0' : 'left-0'} z-30 mt-1 grid min-w-56 gap-px rounded-panel border border-edge bg-panel p-1 shadow-panel`}
        >
          {children(close)}
        </div>
      ) : null}
      {touch ? (
        <Sheet open={open} title={buttonLabel} onClose={close}>
          <div data-testid={ids.menu} role="menu" className={sheetMenuClass}>
            {children(close)}
          </div>
        </Sheet>
      ) : null}
    </span>
  );
}

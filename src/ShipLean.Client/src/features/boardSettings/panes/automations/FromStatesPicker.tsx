import { useEffect, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import type { StateCategory, StateRef } from '@shiplean/core/api/refs';
import { Sheet } from '../../../../touch/Sheet';
import { useTouchShell } from '../../../../touch/useTouchShell';
import { boardSettingsTestIds as ids } from '../../testIds';

const dotColours: Record<StateCategory, string> = {
  proposed: 'bg-(--state-proposed)',
  inProgress: 'bg-(--state-in-progress)',
  resolved: 'bg-(--state-resolved)',
  completed: 'bg-(--state-completed)',
  removed: 'bg-(--state-removed)',
};

const chipClass =
  'inline-flex h-5 min-w-0 max-w-full items-center gap-[5px] rounded-full bg-sunken px-[7px] text-[length:var(--text-xs)] font-medium whitespace-nowrap';

/** A state as a chip. Without a category there is no dot colour of its own (a removed state) or no dot (Any state). */
export function StateChip({
  name,
  category,
  removed,
}: {
  name: string;
  category?: StateCategory;
  removed?: boolean;
}) {
  return (
    <span
      data-removed={removed || undefined}
      title={name}
      className={`${chipClass} ${removed ? 'text-caution line-through' : 'text-ink'}`}
    >
      {category || removed ? (
        <span
          aria-hidden="true"
          className={`size-1.5 flex-none rounded-full ${category ? dotColours[category] : 'bg-ink-muted'}`}
        />
      ) : null}
      <span className="min-w-0 truncate">{name}</span>
    </span>
  );
}

/** The chosen states on the From button: as many chips as fit, then how many more there are. */
function FittingChips({ chosen }: { chosen: StateRef[] }) {
  const box = useRef<HTMLSpanElement>(null);
  const measure = useRef<HTMLSpanElement>(null);
  const [shown, setShown] = useState(chosen.length);
  const names = chosen.map((s) => s.name).join('\n');
  useLayoutEffect(() => {
    const fit = () => {
      if (!box.current || !measure.current) return;
      const widths = [...measure.current.children].map((c) => c.getBoundingClientRect().width);
      const more = widths.pop() ?? 0;
      const gap = 6;
      const room = box.current.clientWidth;
      let used = 0;
      let count = 0;
      for (const [index, width] of widths.entries()) {
        used += width + (index === 0 ? 0 : gap);
        const rest = index === widths.length - 1 ? 0 : more + gap;
        if (used + rest > room) break;
        count = index + 1;
      }
      // The first one always shows, cut short when it is longer than the button.
      setShown(Math.max(1, count));
    };
    fit();
    const observer = new ResizeObserver(fit);
    if (box.current) observer.observe(box.current);
    return () => observer.disconnect();
  }, [names]);
  const hidden = chosen.length - shown;
  return (
    <span ref={box} className="relative flex min-w-0 flex-1 gap-1.5 overflow-hidden">
      {chosen.slice(0, shown).map((s) => (
        <span key={s.id} className="flex min-w-0 [&>span]:min-w-0">
          <StateChip name={s.name} category={s.category} />
        </span>
      ))}
      {hidden > 0 ? <span className={`${chipClass} flex-none text-ink`}>+{hidden}</span> : null}
      <span ref={measure} aria-hidden="true" className="invisible absolute flex w-max gap-1.5">
        {chosen.map((s) => (
          <StateChip key={s.id} name={s.name} category={s.category} />
        ))}
        <span className={chipClass}>+{chosen.length}</span>
      </span>
    </span>
  );
}

type Choice = {
  states: StateRef[];
  /** The live states chosen. */
  selected: string[];
  /** No From state at all. Not the same as nothing ticked: every stored state may have been removed. */
  anyState: boolean;
  /** The To state, which can't also be a From. */
  toId: string;
  /** Takes the new choice in state order, [] for Any state; returns why it was refused, or null. */
  onChange(fromIds: string[]): string | null;
};

const rowClass =
  'flex h-[30px] min-w-0 items-center gap-2 rounded-control px-2 text-[length:var(--text-sm)] text-ink touch:h-10 touch:gap-2.5 touch:text-[length:var(--text-md)]';
const boxClass =
  'm-0 flex-none accent-signal focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-signal touch:size-[18px]';

/** Any state, then a checkbox per live state. The two exclude each other, and clearing the last state is Any state. */
function Options({
  states,
  selected,
  anyState,
  toId,
  onToggle,
}: Omit<Choice, 'onChange'> & { onToggle(next: string[]): void }) {
  const toggle = (id: string) => {
    const ticked = selected.includes(id) ? selected.filter((s) => s !== id) : [...selected, id];
    onToggle(states.filter((s) => ticked.includes(s.id)).map((s) => s.id));
  };
  return (
    <>
      <label data-testid={ids.transitionFromAny} className={rowClass}>
        <input
          type="checkbox"
          className={boxClass}
          checked={anyState}
          onChange={() => onToggle([])}
        />
        Any state
      </label>
      <span className="px-2 pt-1.5 pb-0.5 text-[length:var(--text-2xs)] font-semibold tracking-wider text-ink-muted uppercase">
        Or pick one or more
      </span>
      {states.map((state) => {
        const isTo = state.id === toId;
        const checked = !isTo && selected.includes(state.id);
        return (
          <label
            key={state.id}
            data-testid={ids.transitionFromOption}
            className={`${rowClass} ${checked ? 'bg-signal-soft' : ''} ${isTo ? 'opacity-55' : ''}`}
          >
            <input
              type="checkbox"
              className={boxClass}
              checked={checked}
              disabled={isTo}
              onChange={() => toggle(state.id)}
            />
            <span className="flex min-w-0 items-center gap-1.5">
              <span
                aria-hidden="true"
                className={`size-[7px] flex-none rounded-full ${dotColours[state.category]}`}
              />
              <span className="truncate" title={state.name}>
                {state.name}
              </span>
            </span>
            {isTo ? (
              <span className="ml-auto flex-none text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted">
                is the To state
              </span>
            ) : null}
          </label>
        );
      })}
    </>
  );
}

// Arrows move between the boxes that can be ticked; Space ticks them, as for any checkbox.
function moveFocus(event: KeyboardEvent<HTMLElement>) {
  const boxes = [...event.currentTarget.querySelectorAll<HTMLInputElement>('input:enabled')];
  const at = boxes.indexOf(document.activeElement as HTMLInputElement);
  const to: Record<string, number> = {
    ArrowDown: Math.min(boxes.length - 1, at + 1),
    ArrowUp: Math.max(0, at - 1),
    Home: 0,
    End: boxes.length - 1,
  };
  const next = to[event.key];
  if (next === undefined) return;
  event.preventDefault();
  boxes[next]?.focus();
}

/**
 * Chooses the From states of a transition: a button showing the choice (or `Change From` on a row) that opens a list of
 * checkboxes, as a menu under the button above 900 px and as a bottom sheet below.
 */
export function FromStatesPicker({
  trigger = 'value',
  label = 'From',
  disabled,
  ...choice
}: Choice & { trigger?: 'value' | 'change'; label?: string; disabled: boolean }) {
  const { touch } = useTouchShell();
  const [open, setOpen] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const root = useRef<HTMLSpanElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  const menu = useRef<HTMLDivElement>(null);
  const { states, selected, anyState, onChange } = choice;
  const chosen = states.filter((s) => selected.includes(s.id));
  const menuOpen = open && !touch;

  useEffect(() => {
    if (menuOpen && refusal !== null) menu.current?.scrollIntoView({ block: 'nearest' });
  }, [menuOpen, refusal]);

  useEffect(() => {
    if (!menuOpen) return;
    menu.current?.querySelector<HTMLInputElement>('input:enabled')?.focus({ preventScroll: true });
    menu.current?.scrollIntoView({ block: 'nearest' });
    const outside = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener('pointerdown', outside);
    return () => document.removeEventListener('pointerdown', outside);
  }, [menuOpen]);

  const close = () => {
    setOpen(false);
    button.current?.focus();
  };
  const toggle = () => {
    setRefusal(null);
    setOpen(!open);
  };
  const options = <Options {...choice} onToggle={(next) => setRefusal(onChange(next))} />;
  // Outside what scrolls, so a refused tick is seen however long the list is.
  const why =
    refusal === null ? null : (
      <p role="alert" className="m-0 flex-none px-2 py-1 text-[length:var(--text-xs)] text-caution">
        {refusal}
      </p>
    );

  return (
    <span
      ref={root}
      className="relative flex min-w-0"
      onKeyDown={(event) => {
        // Below 900 px the sheet handles its own Esc.
        if (menuOpen && event.key === 'Escape') {
          // Marked handled, so the settings dialog stays open.
          event.preventDefault();
          close();
        }
      }}
      onBlur={(event) => {
        const next = event.relatedTarget;
        if (menuOpen && next !== null && !root.current?.contains(next)) setOpen(false);
      }}
    >
      {trigger === 'change' ? (
        <button
          ref={button}
          type="button"
          data-testid={ids.transitionChangeFrom}
          aria-label={label}
          aria-haspopup="dialog"
          aria-expanded={open}
          disabled={disabled}
          className="btn h-[22px] text-[length:var(--text-xs)]"
          onClick={toggle}
        >
          Change From
        </button>
      ) : (
        <button
          ref={button}
          type="button"
          data-testid={ids.transitionAddFrom}
          aria-label={`From: ${anyState ? 'Any state' : chosen.map((s) => s.name).join(', ')}`}
          aria-haspopup="dialog"
          aria-expanded={open}
          disabled={disabled}
          className={`flex min-h-7 w-full items-center gap-1.5 rounded-control border border-edge bg-panel px-2 py-0.5 text-left text-[length:var(--text-sm)] text-ink focus-visible:outline-2 focus-visible:-outline-offset-1 focus-visible:outline-signal disabled:opacity-50 touch:min-h-[var(--touch-target)] touch:text-[length:var(--text-input-touch)] ${open ? 'outline-2 -outline-offset-1 outline-signal' : ''}`}
          onClick={toggle}
        >
          {chosen.length === 0 ? (
            <span className="flex-1">Any state</span>
          ) : (
            <FittingChips chosen={chosen} />
          )}
          {touch ? (
            // The Type and To fields beside it are native selects on a phone, which draw a chevron.
            <svg
              aria-hidden="true"
              data-testid={ids.transitionAddFromCaret}
              className="flex-none"
              width="10"
              height="6"
              viewBox="0 0 10 6"
              fill="none"
              stroke="currentColor"
              strokeWidth="1.5"
            >
              <path d="M1 1l4 4 4-4" />
            </svg>
          ) : (
            <span aria-hidden="true">▾</span>
          )}
        </button>
      )}
      {menuOpen ? (
        <div
          ref={menu}
          role="dialog"
          aria-label="From"
          // A press on a state's name lands here, not on the dialog behind, so the list stays open.
          tabIndex={-1}
          className="absolute top-full left-0 z-20 mt-1.5 flex max-h-[min(360px,60vh)] w-[268px] flex-col rounded-panel border border-edge bg-panel p-1 text-left shadow-[var(--shadow-dialog)]"
          onKeyDown={moveFocus}
        >
          <div className="grid min-h-0 grid-cols-[minmax(0,1fr)] gap-px overflow-y-auto">
            {options}
          </div>
          {why}
        </div>
      ) : null}
      {touch ? (
        <Sheet
          open={open}
          title="From"
          onClose={() => setOpen(false)}
          footer={
            <div className="grid min-w-0 flex-1 gap-1">
              {why}
              <button
                type="button"
                data-testid={ids.transitionFromDone}
                className="btn-signal h-10"
                onClick={() => setOpen(false)}
              >
                Done
              </button>
            </div>
          }
        >
          <div
            role="group"
            aria-label="From"
            className="grid min-w-0 grid-cols-[minmax(0,1fr)] gap-2"
            onKeyDown={moveFocus}
          >
            {options}
          </div>
        </Sheet>
      ) : null}
    </span>
  );
}

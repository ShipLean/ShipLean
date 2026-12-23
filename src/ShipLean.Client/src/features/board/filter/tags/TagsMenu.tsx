import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { boardTestIds as ids } from '../../testIds';
import type { TagsFilterProps } from './TagsFilter';
import { TagsPanel } from './TagsPanel';

const WIDTH = 290;

/** "Tags", or "Tags: mobile +1"; No tags comes first in the count. */
function buttonParts(filter: TagsFilterProps['filter']): { name: string | null; more: string } {
  const names = [...(filter.untagged ? ['No tags'] : []), ...(filter.tag ?? [])];
  if (names.length === 0) return { name: null, more: '' };
  return { name: names[0], more: names.length > 1 ? ` +${names.length - 1}` : '' };
}

// The filter bar's Tags button and the 290px panel under it. The panel stays open while tags are ticked; Escape closes it
// and the button gets the focus back, a click outside closes it. It is fixed under the button and placed again after every render and on scroll or resize, inside the window and
// with the list shrinking to the room left under the button.
export function TagsMenu(props: Omit<TagsFilterProps, 'inSheet'>) {
  const [open, setOpen] = useState(false);
  const button = useRef<HTMLButtonElement>(null);
  const panel = useRef<HTMLDivElement>(null);
  const nameSpan = useRef<HTMLSpanElement>(null);
  // The button's own text names the tags, so a title would be read twice; it is set only when the name is cut.
  const [cut, setCut] = useState(false);
  const picked = (props.filter.tag?.length ?? 0) > 0 || props.filter.untagged === true;

  // Under the button, inside the window, with the room left under it. Written on the panel itself, not in state: the
  // button moves without a scroll or a resize when the toolbar wraps (the first tag adds a note), so this runs after
  // every render while the panel is open.
  function place() {
    const box = panel.current;
    if (!box || !button.current) return;
    const rect = button.current.getBoundingClientRect();
    box.style.left = `${Math.max(8, Math.min(rect.left, window.innerWidth - WIDTH - 8))}px`;
    box.style.top = `${rect.bottom + 4}px`;
    box.style.maxHeight = `${Math.max(120, window.innerHeight - rect.bottom - 4 - 8)}px`;
  }

  useLayoutEffect(place);

  useLayoutEffect(() => {
    const name = nameSpan.current;
    setCut(name !== null && name.scrollWidth > name.clientWidth);
  }, [props.filter.tag, props.filter.untagged]);

  useEffect(() => {
    if (!open) return undefined;
    // The panel is fixed, so it follows the button when the page, the board or the window moves.
    window.addEventListener('scroll', place, true);
    window.addEventListener('resize', place);
    return () => {
      window.removeEventListener('scroll', place, true);
      window.removeEventListener('resize', place);
    };
  }, [open]);

  useEffect(() => {
    if (!open) return undefined;
    const outside = (event: MouseEvent) => {
      const target = event.target as Node;
      if (!button.current?.contains(target) && !panel.current?.contains(target)) setOpen(false);
    };
    const escape = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return;
      setOpen(false);
      button.current?.focus();
    };
    document.addEventListener('mousedown', outside);
    document.addEventListener('keydown', escape);
    return () => {
      document.removeEventListener('mousedown', outside);
      document.removeEventListener('keydown', escape);
    };
  }, [open]);

  function toggle() {
    setOpen(!open);
  }

  const label = buttonParts(props.filter);
  const full = label.name === null ? undefined : `Tags: ${label.name}${label.more}`;
  return (
    <>
      <button
        ref={button}
        title={cut ? full : undefined}
        type="button"
        data-testid={ids.tagsOpen}
        aria-expanded={open}
        className={`btn-ghost${picked ? ' border border-signal bg-signal-soft text-ink' : ''}`}
        onClick={toggle}
      >
        <span className="block min-w-0 max-w-full">
          Tags
          {label.name === null ? null : (
            <>
              :{' '}
              <span ref={nameSpan} className="inline-block max-w-[180px] truncate align-bottom">
                {label.name}
              </span>
              {label.more}
            </>
          )}
        </span>
        <span aria-hidden="true">{'\u00a0'}▾</span>
      </button>
      {open ? (
        <div
          ref={panel}
          className="fixed z-45 flex w-[290px] flex-col rounded-panel border border-edge bg-panel p-2 shadow-[var(--shadow-dialog)]"
        >
          <TagsPanel {...props} focusAfterClear />
        </div>
      ) : null}
    </>
  );
}

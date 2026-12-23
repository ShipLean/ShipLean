import { useEffect, useRef, useState } from 'react';
import { boardTestIds as ids } from '../../testIds';
import type { TagsFilterProps } from './TagsFilter';
import { TagsPanel } from './TagsPanel';

const WIDTH = 290;

/** "Tags", or "Tags: mobile +1"; No tags comes first in the count. */
function buttonLabel(filter: TagsFilterProps['filter']): string {
  const names = [...(filter.untagged ? ['No tags'] : []), ...(filter.tag ?? [])];
  if (names.length === 0) return 'Tags';
  return `Tags: ${names[0]}${names.length > 1 ? ` +${names.length - 1}` : ''}`;
}

// The filter bar's Tags button and the 290px panel under it. The panel stays open while tags are ticked; Escape closes it
// and the button gets the focus back, a click outside closes it. It is placed once, inside the window.
export function TagsMenu(props: Omit<TagsFilterProps, 'inSheet'>) {
  const [anchor, setAnchor] = useState<{ left: number; top: number } | null>(null);
  const button = useRef<HTMLButtonElement>(null);
  const panel = useRef<HTMLDivElement>(null);
  const picked = (props.filter.tag?.length ?? 0) > 0 || props.filter.untagged === true;

  // Under the button, inside the window.
  function place() {
    const rect = button.current!.getBoundingClientRect();
    return {
      left: Math.max(8, Math.min(rect.left, window.innerWidth - WIDTH - 8)),
      top: rect.bottom + 4,
    };
  }

  const isOpen = anchor !== null;
  useEffect(() => {
    if (!isOpen) return undefined;
    // The panel is fixed, so it follows the button when the page, the board or the window moves.
    const follow = () => setAnchor(place());
    window.addEventListener('scroll', follow, true);
    window.addEventListener('resize', follow);
    return () => {
      window.removeEventListener('scroll', follow, true);
      window.removeEventListener('resize', follow);
    };
  }, [isOpen]);

  useEffect(() => {
    if (anchor === null) return undefined;
    const outside = (event: MouseEvent) => {
      const target = event.target as Node;
      if (!button.current?.contains(target) && !panel.current?.contains(target)) setAnchor(null);
    };
    const escape = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return;
      setAnchor(null);
      button.current?.focus();
    };
    document.addEventListener('mousedown', outside);
    document.addEventListener('keydown', escape);
    return () => {
      document.removeEventListener('mousedown', outside);
      document.removeEventListener('keydown', escape);
    };
  }, [anchor]);

  function toggle() {
    if (anchor !== null) return setAnchor(null);
    setAnchor(place());
  }

  return (
    <>
      <button
        ref={button}
        type="button"
        data-testid={ids.tagsOpen}
        aria-haspopup="dialog"
        aria-expanded={anchor !== null}
        className={`btn-ghost${picked ? ' border border-signal bg-signal-soft text-ink' : ''}`}
        onClick={toggle}
      >
        {buttonLabel(props.filter)}
        <span aria-hidden="true">{'\u00a0'}▾</span>
      </button>
      {anchor === null ? null : (
        <div
          ref={panel}
          className="fixed z-45 w-[290px] rounded-panel border border-edge bg-panel p-2 shadow-[var(--shadow-dialog)]"
          style={{ left: anchor.left, top: anchor.top }}
        >
          <TagsPanel {...props} scrolls />
        </div>
      )}
    </>
  );
}

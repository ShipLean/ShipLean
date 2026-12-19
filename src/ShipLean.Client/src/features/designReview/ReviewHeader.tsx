import { useEffect } from 'react';
import { CommentIcon } from './ReviewIcons';
import { useReview } from './reviewState';
import { designReviewTestIds as ids } from './testIds';

// "Review", the version and when it was uploaded, and the click-to-comment toggle (key C). The toggle tells the frame the mode.
export function ReviewHeader() {
  const { mode, setMode, shownDesign } = useReview();
  const { version, uploadedLabel, uploadedBy } = shownDesign;
  // The frame may still show an older version than the latest read (a new one waits while you write): the header says what is on screen.
  const label = `v${String(version)} · ${uploadedLabel}`;

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      const target = event.target;
      const typing =
        target instanceof HTMLElement &&
        (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName));
      if (typing || event.ctrlKey || event.metaKey || event.altKey) return;
      if (event.key === 'c' || event.key === 'C') setMode(!mode);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [mode, setMode]);

  return (
    <div
      data-testid={ids.header}
      className="flex min-h-11 flex-none items-center gap-2 border-b border-edge px-3 py-1.5"
    >
      <b className="text-[length:var(--text-md)] font-semibold">Review</b>
      <span
        data-testid={ids.version}
        title={uploadedBy === null ? undefined : `Uploaded by ${uploadedBy}`}
        className="min-w-0 flex-1 truncate text-[length:var(--text-xs)] text-ink-muted"
      >
        {label}
      </span>
      <button
        type="button"
        data-testid={ids.modeToggle}
        aria-pressed={mode}
        title="Turn this off to click around the design without commenting"
        className="btn aria-pressed:border-signal aria-pressed:bg-signal-soft"
        onClick={() => setMode(!mode)}
      >
        <CommentIcon />
        Click to comment
        <kbd className="rounded-[3px] border border-edge px-1 font-mono text-[10px] leading-[14px] font-semibold text-ink-muted touch:hidden">
          C
        </kbd>
      </button>
    </div>
  );
}

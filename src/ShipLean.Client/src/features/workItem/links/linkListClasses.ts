// The desktop links list is the mock-up's `.lst`: one bordered box, a line between rows, and a pale heading row per
// link type. At touch (900px and below) the list keeps its loose rows: callers use these only off touch.

export const deskList =
  'grid grid-cols-[minmax(0,1fr)] overflow-hidden rounded-panel border border-edge bg-panel';

export const deskRow =
  'flex min-h-[30px] items-center gap-1.5 border-t border-edge/60 pr-1 pl-2 text-[length:var(--text-sm)] first:border-t-0';

export const deskGroup =
  'flex min-h-[22px] items-center border-t border-edge/60 bg-[color-mix(in_srgb,var(--color-surface-2)_50%,var(--color-surface))] pr-1 pl-2 text-[length:var(--text-2xs)] font-semibold tracking-[.05em] text-ink-muted uppercase first:border-t-0';

// A linked work item's key: mono and muted on one line on desktop (`.wikey`), the accent link at touch.
export const deskKey =
  'shrink-0 font-[family-name:var(--font-mono)] text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted hover:text-signal hover:underline';
export const deskTitle = 'min-w-0 flex-1 truncate';

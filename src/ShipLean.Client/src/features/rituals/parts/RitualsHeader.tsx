import type { ReactNode } from 'react';
import { ritualsTestIds } from '../testIds';

// The bar at the top of every Rituals screen (design/screens/rituals.light.png, ritual.light.png, ritual-form.light.png): the
// title, what sits beside it (a ritual's switch), a line of subtitle and the buttons at the right end. It runs edge to edge
// under the top bar, so a screen cancels the page's gutter around it. A long title wraps, and on a phone the buttons drop
// under it.
export function RitualsHeader({
  title,
  subtitle,
  beside,
  actions,
}: {
  title: string;
  subtitle?: string;
  beside?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <header className="flex min-w-0 flex-wrap items-center gap-x-3 gap-y-2 border-b border-edge bg-panel px-4 py-3 touch:px-3">
      <h1
        data-testid={ritualsTestIds.pageTitle}
        className="m-0 min-w-0 text-[length:var(--text-lg)] leading-[1.3] font-semibold break-words text-ink"
      >
        {title}
      </h1>
      {beside}
      {subtitle === undefined ? null : (
        <span
          data-testid={ritualsTestIds.pageSubtitle}
          className="min-w-0 text-[length:var(--text-md)] text-ink-muted touch:basis-full"
        >
          {subtitle}
        </span>
      )}
      {actions === undefined ? null : (
        <div className="ml-auto flex flex-wrap items-center gap-2">{actions}</div>
      )}
    </header>
  );
}

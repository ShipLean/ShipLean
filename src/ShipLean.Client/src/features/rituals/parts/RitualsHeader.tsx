import type { ReactNode } from 'react';
import { ritualsTestIds } from '../testIds';

// The bar at the top of every Rituals screen (design/screens/rituals.light.png, ritual.light.png, ritual-form.light.png,
// rituals-phone.light.png, ritual-phone.light.png): the title, what sits beside it (a ritual's switch) and a line of subtitle in
// one group that can shrink, and the buttons in another at the right end. It runs edge to edge under the top bar, so a screen
// cancels the page's gutter around it. On a desktop the buttons stay on the title's line and a long title wraps beside them.
// On a phone the subtitle is hidden and the groups wrap: buttons that fit stay at the right of the title, buttons that don't
// drop under it at the left. The bar is 51 px tall with a 28 px button: the mock-up's `.head` pads it 11 px (10 px on a phone).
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
    <header
      data-testid={ritualsTestIds.header}
      className="flex min-w-0 items-center justify-between gap-x-3 gap-y-2 border-b border-edge bg-panel px-4 py-[11px] touch:flex-wrap touch:gap-[10px] touch:px-3 touch:py-[10px]"
    >
      <div className="flex min-w-0 items-center gap-x-3 touch:gap-x-[10px]">
        <h1
          data-testid={ritualsTestIds.pageTitle}
          className="m-0 min-w-0 text-[length:var(--text-lg)] leading-[1.3] font-semibold break-words text-ink touch:leading-[1.25]"
        >
          {title}
        </h1>
        {beside}
        {subtitle === undefined ? null : (
          <span
            data-testid={ritualsTestIds.pageSubtitle}
            className="min-w-0 text-[length:var(--text-sm)] text-ink-muted touch:hidden"
          >
            {subtitle}
          </span>
        )}
      </div>
      {actions === undefined ? null : (
        <div className="flex flex-none items-center gap-2 touch:gap-[10px]">{actions}</div>
      )}
    </header>
  );
}

import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';

// One link of the side menu: a section (with its icon) or a sub-item under Sprints. At 900px and below (the touch drawer)
// every link is a full touch target.
export function NavItem({
  to,
  icon,
  active,
  sub = false,
  testId,
  title,
  children,
}: {
  to: string;
  icon?: ReactNode;
  active: boolean;
  sub?: boolean;
  testId: string;
  // A tooltip that repeats words already in the link's content.
  title?: string;
  children: ReactNode;
}) {
  const shape = sub
    ? 'h-[26px] pl-8 text-[length:var(--text-sm)] font-normal touch:h-(--touch-target)'
    : 'h-[30px] font-medium touch:h-(--touch-target)';
  const state = active
    ? sub
      ? 'bg-signal-soft text-ink'
      : 'bg-panel font-semibold text-ink shadow-panel'
    : 'text-ink-muted hover:bg-panel/60 hover:text-ink';
  return (
    <Link
      to={to}
      data-testid={testId}
      title={title}
      // A title is also read out as the link's description: an empty one of its own stops the words being heard twice.
      aria-description={title === undefined ? undefined : ''}
      aria-current={active ? 'page' : undefined}
      className={`flex flex-none items-center gap-2 rounded-control px-2 no-underline ${shape} ${state}`}
    >
      {icon ? (
        <span aria-hidden="true" className="w-4 flex-none text-center">
          {icon}
        </span>
      ) : null}
      {children}
    </Link>
  );
}

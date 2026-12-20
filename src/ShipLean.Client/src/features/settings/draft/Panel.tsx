import type { ReactNode } from 'react';

export function Panel({
  title,
  testId,
  badge,
  count,
  action,
  children,
}: {
  title: string;
  testId?: string;
  badge?: string;
  /** A muted number after the title (how many things the panel lists). */
  count?: number;
  /** At the right end of the header. */
  action?: ReactNode;
  children: ReactNode;
}) {
  return (
    <section
      aria-label={title}
      data-testid={testId}
      className="mb-4 rounded-panel border border-edge bg-panel touch:mb-3"
    >
      <header className="flex items-center gap-2 border-b border-edge px-4 py-2">
        <h2 className="text-[length:var(--text-md)] font-semibold text-ink">{title}</h2>
        {badge === undefined ? null : (
          <span className="rounded-full bg-signal-soft px-[7px] text-[length:var(--text-xs)] font-medium text-ink">
            {badge}
          </span>
        )}
        {count === undefined ? null : (
          <span className="text-[length:var(--text-sm)] text-ink-muted">{count}</span>
        )}
        {action === undefined ? null : (
          <div className="ml-auto flex items-center gap-2">{action}</div>
        )}
      </header>
      <div className="grid gap-3 p-4">{children}</div>
    </section>
  );
}

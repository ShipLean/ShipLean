import type { ReactNode } from 'react';

// One titled panel of the Tokens page: a heading, a muted note beside it, and an optional right-hand note.
export function TokenPanel({
  title,
  note,
  right,
  testId,
  children,
}: {
  title: string;
  note?: string;
  right?: ReactNode;
  testId?: string;
  children: ReactNode;
}) {
  return (
    <section data-testid={testId} className="panel min-w-0 overflow-hidden">
      <header className="flex items-baseline gap-2 border-b border-edge px-3 py-2">
        <h2 className="m-0 text-[length:var(--text-md)] font-semibold">{title}</h2>
        {note === undefined ? null : (
          <span className="text-[length:var(--text-xs)] text-ink-muted touch:hidden">{note}</span>
        )}
        <span className="flex-1" />
        {right === undefined ? null : (
          <span className="text-[length:var(--text-xs)] text-ink-muted">{right}</span>
        )}
      </header>
      {children}
    </section>
  );
}

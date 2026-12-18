import type { ReactNode } from 'react';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';

// Above 900px a cell of the strip (work-item.html .fcell): at least 54px high, a light line on its right (none after the
// last) and a 10.5px label. At touch the strip's tile grid lays the cells out, so the cell only stacks label over control.
const cellClass =
  'grid min-h-[54px] content-center gap-0.5 border-r border-r-[color-mix(in_srgb,var(--color-border)_60%,transparent)] py-1.5 pr-3 pl-2 last:border-r-0';
const labelClass =
  'flex items-center gap-1 text-[length:var(--text-2xs)] font-semibold tracking-[.05em] whitespace-nowrap text-ink-muted uppercase';
const touchCellClass = 'grid content-start gap-1';
const touchLabelClass =
  'flex items-center gap-1 text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase';

// One cell of the fields strip: the label (with an accent dot while the field has an unsaved change) over its control.
export function FieldCell({
  label,
  field,
  changed,
  htmlFor,
  className = '',
  children,
}: {
  label: string;
  field: string;
  changed: boolean;
  htmlFor?: string;
  className?: string;
  children: ReactNode;
}) {
  const { touch } = useTouchShell();
  return (
    <div data-field={field} className={`${touch ? touchCellClass : cellClass} ${className}`}>
      <label htmlFor={htmlFor} className={touch ? touchLabelClass : labelClass}>
        {label}
        {changed ? (
          <span
            data-testid={ids.changedDot}
            role="img"
            aria-label="Unsaved change"
            className="size-1.5 rounded-full bg-signal"
          />
        ) : null}
      </label>
      {children}
    </div>
  );
}

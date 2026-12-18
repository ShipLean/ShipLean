import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';
import { FieldCell } from './FieldCell';

const priorities = [1, 2, 3, 4] as const;

// Above 900px a segmented control whose chosen number is soft blue (work-item.html .seg.prio); at touch the full-width
// row with the chosen number solid blue.
const groupClass = {
  desktop: 'inline-flex h-7 overflow-hidden rounded-control border border-edge bg-panel',
  touch: 'inline-flex h-7 overflow-hidden rounded-control border border-edge touch:flex touch:h-9',
};
const buttonClass = (touch: boolean, chosen: boolean): string => {
  if (touch)
    return `w-7 text-[length:var(--text-sm)] touch:flex-1 touch:text-[length:var(--text-base)] ${
      chosen ? 'bg-signal font-semibold text-signal-ink' : 'bg-panel text-ink hover:bg-signal-soft'
    }`;
  return `inline-flex w-[26px] items-center justify-center border-r border-edge text-[length:var(--text-sm)] tabular-nums last:border-r-0 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-signal ${
    chosen
      ? 'bg-signal-soft font-semibold text-ink'
      : 'bg-transparent text-ink-muted hover:bg-sunken hover:text-ink'
  }`;
};

export function PriorityField({
  value,
  changed,
  onChange,
}: {
  value: number;
  changed: boolean;
  onChange: (priority: number) => void;
}) {
  const { touch } = useTouchShell();
  return (
    <FieldCell label="Priority" field="priority" changed={changed} className="touch:col-span-2">
      <div
        data-testid={ids.priority}
        role="group"
        aria-label="Priority, 1 is highest"
        className={touch ? groupClass.touch : groupClass.desktop}
      >
        {priorities.map((priority) => (
          <button
            key={priority}
            type="button"
            data-priority={priority}
            aria-pressed={value === priority}
            className={buttonClass(touch, value === priority)}
            onClick={() => onChange(priority)}
          >
            {priority}
          </button>
        ))}
      </div>
    </FieldCell>
  );
}

import { useState } from 'react';
import type { ChecklistItem } from '@shiplean/core/api/persisted';
import { Chip } from '../../../components/Chip';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';
import { inputClass } from './inputClasses';

// A Story's acceptance criteria as a checklist with an `n/m met` chip. On desktop the criteria and the add row sit in one
// bordered box with a line between rows (the mock-up's `.checklist`); at touch they stay loose rows with the add input
// under them.
export function CriteriaSection({
  value,
  changed,
  onChange,
}: {
  value: ChecklistItem[];
  changed: boolean;
  onChange: (criteria: ChecklistItem[]) => void;
}) {
  const [text, setText] = useState('');
  const { touch } = useTouchShell();
  const met = value.filter((c) => c.done).length;
  const add = () => {
    const next = text.trim();
    if (next === '') return;
    setText('');
    onChange([...value, { text: next, done: false }]);
  };
  const input = (
    <input
      data-testid={ids.criterionInput}
      aria-label="Add a criterion"
      placeholder="+ Add a criterion, then Enter"
      autoComplete="off"
      className={
        touch
          ? `${inputClass} touch:h-10`
          : 'h-6 min-w-0 flex-1 rounded-control border border-dashed border-edge bg-transparent px-2 text-[length:var(--text-sm)] text-ink focus-visible:outline-2 focus-visible:outline-signal'
      }
      value={text}
      onChange={(event) => setText(event.target.value)}
      onKeyDown={(event) => {
        if (event.key === 'Enter') {
          event.preventDefault();
          add();
        }
      }}
    />
  );
  return (
    <section data-testid={ids.criteria} data-field="acceptanceCriteria" className="grid gap-2">
      <header className="flex items-center gap-2">
        <h2 className="flex items-center gap-1 text-[length:var(--text-md)] font-semibold">
          Acceptance criteria
          {changed ? (
            <span
              role="img"
              aria-label="Unsaved change"
              className="size-1.5 rounded-full bg-signal"
            />
          ) : null}
        </h2>
        <span data-testid={ids.criteriaMet}>
          <Chip tone={value.length > 0 && met === value.length ? 'ok' : 'muted'}>
            {met}/{value.length} met
          </Chip>
        </span>
      </header>
      <ul className={touch ? 'grid gap-1' : boxClass}>
        {value.map((criterion, index) => (
          <li
            key={index}
            className={
              touch ? 'flex items-center gap-2 touch:min-h-[var(--touch-target)]' : boxRowClass
            }
          >
            <label
              className={
                touch
                  ? 'flex flex-1 items-center gap-2 text-[length:var(--text-base)] touch:min-h-[var(--touch-target)]'
                  : 'flex flex-1 cursor-pointer items-center gap-2 text-[length:var(--text-sm)]'
              }
            >
              <input
                type="checkbox"
                data-testid={ids.criterion}
                className={touch ? 'touch:size-5 touch:shrink-0' : 'm-0 accent-signal'}
                checked={criterion.done}
                onChange={() =>
                  onChange(value.map((c, i) => (i === index ? { ...c, done: !c.done } : c)))
                }
              />
              <span className={criterion.done ? doneClass(touch) : ''}>{criterion.text}</span>
            </label>
            <button
              type="button"
              data-testid={ids.criterionRemove}
              aria-label="Remove criterion"
              className="text-ink-muted hover:text-ink touch:inline-flex touch:size-[var(--touch-target)] touch:shrink-0 touch:items-center touch:justify-center touch:text-[length:var(--text-lg)]"
              onClick={() => onChange(value.filter((_, i) => i !== index))}
            >
              ×
            </button>
          </li>
        ))}
        {touch ? null : <li className={`${boxRowClass} bg-canvas`}>{input}</li>}
      </ul>
      {touch ? input : null}
    </section>
  );
}

const boxClass = 'grid overflow-hidden rounded-panel border border-edge';
const boxRowClass =
  'flex min-h-[30px] items-center gap-2 border-t border-edge/60 px-2 first:border-t-0';
const doneClass = (touch: boolean) =>
  touch
    ? 'text-ink-muted line-through'
    : 'text-ink-muted line-through decoration-[color-mix(in_srgb,var(--color-muted)_60%,transparent)]';

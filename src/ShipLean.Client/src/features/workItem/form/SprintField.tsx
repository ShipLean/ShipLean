import { useId } from 'react';
import type { SprintRef } from '@shiplean/core/api/refs';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';
import { useProjectSprints } from '../workItemApi';
import { FieldCell } from './FieldCell';
import { selectClass } from './inputClasses';

const BACKLOG = '';

// Above 900px the select has no border until hover (work-item.html .fsel); at touch the bordered control.
const cellSelectClass =
  'relative -left-1.5 h-7 cursor-pointer rounded-control border border-transparent bg-transparent px-1 text-[length:var(--text-sm)] text-ink hover:border-edge hover:bg-panel focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-signal';

export function SprintField({
  projectId,
  value,
  changed,
  onChange,
}: {
  projectId: string;
  value: SprintRef | null;
  changed: boolean;
  onChange: (sprint: SprintRef | null) => void;
}) {
  const { touch } = useTouchShell();
  const selectId = useId();
  const sprints = useProjectSprints(projectId);
  const open = (sprints.data ?? []).filter((sprint) => sprint.status !== 'past');
  const options: SprintRef[] = [...open];
  if (value && !options.some((sprint) => sprint.id === value.id)) options.unshift(value);
  return (
    <FieldCell label="Sprint" field="sprint" changed={changed} htmlFor={selectId}>
      <select
        id={selectId}
        data-testid={ids.sprint}
        className={touch ? `${selectClass} touch:h-9 touch:w-full touch:min-w-0` : cellSelectClass}
        value={value?.id ?? BACKLOG}
        onChange={(event) =>
          onChange(options.find((sprint) => sprint.id === event.target.value) ?? null)
        }
      >
        <option value={BACKLOG}>Backlog</option>
        {options.map((sprint) => (
          <option key={sprint.id} value={sprint.id}>
            {sprint.name}
            {sprint.status === 'current' ? ' (current)' : ''}
          </option>
        ))}
      </select>
    </FieldCell>
  );
}

import { useRef, useState, type KeyboardEvent } from 'react';
import { ApiRequestError } from '@shiplean/core/api/client';
import { WORK_ITEM_TYPE_IDS, type WorkItemTypeId } from '@shiplean/core/api/refs';
import { isStoryLevel, typeName } from '@shiplean/core/api/workItemTypes';
import { useCreateOnTaskboard } from '../taskboardApi';
import type { TaskboardScope } from '../taskboardScope';
import { useTouchShell } from '../../../touch/useTouchShell';
import { taskboardTestIds as ids } from '../testIds';

/** The type select is 80px wide at touch, so each type has a one-word phone label; desktop keeps the full type name. */
const PHONE_LABELS: Partial<Record<WorkItemTypeId, string>> = {
  story: 'Story',
  bug: 'Bug',
  action: 'Action',
};

const types = WORK_ITEM_TYPE_IDS.filter(isStoryLevel).map((id) => ({
  id,
  label: typeName(id),
  phoneLabel: PHONE_LABELS[id] ?? typeName(id),
}));

/** "+ Add story or bug": creates the item on this board and stays open for the next one. Esc closes it on desktop; at touch a ✕ button does. */
export function AddStoryBox({
  projectId,
  scope,
  destination,
  onClose,
}: {
  projectId: string;
  scope: TaskboardScope;
  /** What the helper line names at touch: the Feature key on the Feature board, the sprint name on the Taskboard. The No Feature board's line names neither. */
  destination: string;
  onClose: () => void;
}) {
  // Action items are on the Stories board, not the No Feature board: one added there would never show.
  const offered = scope.kind === 'noFeature' ? types.filter((t) => t.id !== 'action') : types;
  const [type, setType] = useState<WorkItemTypeId>('story');
  const [title, setTitle] = useState('');
  const input = useRef<HTMLInputElement>(null);
  const create = useCreateOnTaskboard(projectId, scope);
  const { touch } = useTouchShell();

  function add() {
    const text = title.trim();
    if (text === '' || create.isPending) return;
    create.mutate(
      { type, title: text, parentId: null },
      {
        onSuccess: () => {
          setTitle('');
          input.current?.focus();
        },
      },
    );
  }

  function onKeyDown(event: KeyboardEvent) {
    if (event.key === 'Enter') add();
    else if (event.key === 'Escape') onClose();
  }

  return (
    <div
      data-testid={ids.addStoryBox}
      className="grid grid-cols-[minmax(0,1fr)] gap-1 px-4 py-2 touch:px-3"
    >
      <div className="flex items-center gap-2 touch:gap-1">
        <select
          data-testid={ids.addStoryType}
          aria-label="Type"
          className="field touch:w-[5.5rem]"
          value={type}
          onChange={(event) => setType(event.target.value as WorkItemTypeId)}
          onKeyDown={onKeyDown}
        >
          {offered.map((option) => (
            <option key={option.id} value={option.id}>
              {touch ? option.phoneLabel : option.label}
            </option>
          ))}
        </select>
        <input
          ref={input}
          autoFocus
          data-testid={ids.addStoryTitle}
          aria-label="Title"
          className="field flex-1 touch:min-w-0 touch:placeholder:text-[length:var(--text-sm)]"
          placeholder={
            touch
              ? 'Title of the story or bug'
              : {
                  sprint: 'Title, then Enter to add to this sprint',
                  feature: 'Title, then Enter to add under this Feature',
                  noFeature: 'Title, then Enter to add with no Feature',
                }[scope.kind]
          }
          value={title}
          onChange={(event) => setTitle(event.target.value)}
          onKeyDown={onKeyDown}
        />
        <button
          type="button"
          data-testid={ids.addStorySubmit}
          className="btn-signal touch:h-[var(--touch-target)] touch:min-w-[var(--touch-target)]"
          onClick={add}
        >
          Add
        </button>
        <button
          type="button"
          data-testid={ids.addStoryClose}
          className="btn-ghost touch:h-[var(--touch-target)] touch:min-w-[var(--touch-target)]"
          aria-label={touch ? 'Close' : undefined}
          onClick={onClose}
        >
          {touch ? '✕' : 'Esc'}
        </button>
      </div>
      {touch ? (
        <p
          data-testid={ids.addStoryHelp}
          className="m-0 text-[length:var(--text-2xs)] text-ink-muted"
        >
          {
            {
              sprint: `Adds it to ${destination}, at the bottom. Stays open for the next one.`,
              feature: `Adds it under ${destination}, in the Backlog. Stays open for the next one.`,
              noFeature: 'Adds it with no Feature. Stays open for the next one.',
            }[scope.kind]
          }
        </p>
      ) : null}
      {create.error ? (
        <span
          data-testid={ids.addStoryError}
          role="alert"
          className="text-[length:var(--text-sm)] text-alert"
        >
          {create.error instanceof ApiRequestError
            ? create.error.message
            : 'Could not add the item.'}
        </span>
      ) : null}
    </div>
  );
}

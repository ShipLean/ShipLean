import { useState } from 'react';
import type { BoardTypeStatesDto } from '@shiplean/core/api/boards';
import type { TransitionJson } from '@shiplean/core/api/persisted';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { boardSettingsTestIds as ids } from '../../testIds';
import { FromStatesPicker } from './FromStatesPicker';
import { liveStatesOf, newTransition, refusalFor, TRANSITION_TYPE_LABELS } from './transitionEdits';

// A select is as wide as its longest option unless it may shrink.
const selectClass = 'field h-7 w-full min-w-0 touch:h-[var(--touch-target)]';

/** Type (when the board has more than one), From (Any state or live states) and To; refuses a duplicate inline. */
export function AddTransitionForm({
  types,
  states,
  transitions,
  readOnly,
  onAdd,
}: {
  types: WorkItemTypeId[];
  states: BoardTypeStatesDto[];
  transitions: TransitionJson[];
  readOnly: boolean;
  onAdd(next: TransitionJson): void;
}) {
  const [type, setType] = useState<WorkItemTypeId>(types[0] ?? 'story');
  const [fromIds, setFromIds] = useState<string[]>([]);
  const [toId, setToId] = useState('');
  const [refusal, setRefusal] = useState<string | null>(null);
  const live = liveStatesOf(states, type);

  const add = () => {
    const to = live.find((s) => s.id === toId);
    if (to === undefined) return;
    const froms = live
      .filter((s) => fromIds.includes(s.id))
      .map((s) => ({ stateId: s.id, name: s.name }));
    const toRef = { stateId: to.id, name: to.name };
    const refused = refusalFor(transitions, type, froms, toRef);
    setRefusal(refused);
    if (refused !== null) return;
    onAdd(newTransition(type, froms, toRef));
    setFromIds([]);
    setToId('');
  };
  const pickType = (next: WorkItemTypeId) => {
    setType(next);
    setFromIds([]);
    setToId('');
    setRefusal(null);
  };

  return (
    <div className="grid gap-1.5">
      <div className="flex flex-wrap items-end gap-2">
        {types.length > 1 ? (
          <label className="grid max-w-full min-w-0 grid-cols-[minmax(0,1fr)] gap-0.5 text-[length:var(--text-xs)] text-ink-muted">
            Type
            <select
              data-testid={ids.transitionAddType}
              className={selectClass}
              value={type}
              disabled={readOnly}
              onChange={(event) => pickType(event.target.value as WorkItemTypeId)}
            >
              {types.map((t) => (
                <option key={t} value={t}>
                  {TRANSITION_TYPE_LABELS[t] ?? t}
                </option>
              ))}
            </select>
          </label>
        ) : null}
        <div className="grid w-[230px] gap-0.5 text-[length:var(--text-xs)] text-ink-muted phone:w-auto phone:flex-1 phone:basis-[200px]">
          <span aria-hidden="true">From</span>
          <FromStatesPicker
            states={live}
            selected={fromIds}
            anyState={fromIds.length === 0}
            toId={toId}
            disabled={readOnly}
            onChange={(next) => {
              setFromIds(next);
              setRefusal(null);
              return null;
            }}
          />
        </div>
        <label className="grid max-w-full min-w-0 grid-cols-[minmax(0,1fr)] gap-0.5 text-[length:var(--text-xs)] text-ink-muted">
          To
          <select
            data-testid={ids.transitionAddTo}
            className={selectClass}
            value={toId}
            disabled={readOnly}
            onChange={(event) => {
              const next = event.target.value;
              setToId(next);
              setFromIds((ids) => ids.filter((id) => id !== next));
              setRefusal(null);
            }}
          >
            <option value="">Choose a state</option>
            {live.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </select>
        </label>
        <button
          type="button"
          data-testid={ids.transitionAdd}
          disabled={readOnly || toId === ''}
          className="btn"
          onClick={add}
        >
          + Add transition
        </button>
      </div>
      {refusal === null ? null : (
        <p
          role="alert"
          data-testid={ids.transitionAddRefusal}
          className="m-0 text-[length:var(--text-xs)] text-caution"
        >
          {refusal}
        </p>
      )}
    </div>
  );
}

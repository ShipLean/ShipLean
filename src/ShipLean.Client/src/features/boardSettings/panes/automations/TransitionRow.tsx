import { Fragment, type ReactNode } from 'react';
import type { StateRefJson, TransitionJson } from '@shiplean/core/api/persisted';
import type { StateRef } from '@shiplean/core/api/refs';
import { useTouchShell } from '../../../../touch/useTouchShell';
import { boardSettingsTestIds as ids } from '../../testIds';
import { FromStatesPicker, StateChip } from './FromStatesPicker';
import { actionSummary, fromsOf, TRANSITION_TYPE_LABELS, transitionLabel } from './transitionEdits';

/**
 * One transition: its states as chips with Change From, the Invalid badge and reason or what was removed, a summary of
 * its actions, delete. `actions` is where the action editor goes (below the summary). Below 900 px Change From and
 * Delete are a line of their own.
 */
export function TransitionRow({
  transition,
  states,
  invalid,
  removedNote,
  readOnly,
  actions,
  onChangeFrom,
  onDelete,
}: {
  transition: TransitionJson;
  /** The live states of the transition's type, in state order. */
  states: StateRef[];
  /** Why it can never fire, or null. */
  invalid: string | null;
  /** Which From states were removed while it still fires, or null. */
  removedNote: string | null;
  readOnly: boolean;
  actions?: ReactNode;
  /** Takes the chosen live state ids; returns why they were refused, or null. */
  onChangeFrom(fromIds: string[]): string | null;
  onDelete(): void;
}) {
  const { touch } = useTouchShell();
  const label = transitionLabel(transition);
  const froms = fromsOf(transition);
  const chip = (ref: StateRefJson) => {
    const live = states.find((s) => s.id === ref.stateId);
    return <StateChip name={live?.name ?? ref.name} category={live?.category} removed={!live} />;
  };
  const buttons = (
    <div className="flex flex-1 items-center gap-2">
      <FromStatesPicker
        trigger="change"
        label={`Change From of ${label}`}
        states={states}
        selected={froms.map((f) => f.stateId).filter((id) => states.some((s) => s.id === id))}
        anyState={froms.length === 0}
        toId={transition.to.stateId}
        disabled={readOnly}
        onChange={onChangeFrom}
      />
      <span className="flex-1" />
      <button
        type="button"
        data-testid={ids.transitionDelete}
        disabled={readOnly}
        aria-label={`Delete ${label}`}
        className="btn-plain h-6"
        onClick={onDelete}
      >
        Delete
      </button>
    </div>
  );
  return (
    <div
      data-testid={ids.transitionRow}
      className="grid grid-cols-[minmax(0,1fr)] gap-1.5 rounded-panel border border-edge bg-panel p-2.5"
    >
      <div className="flex flex-wrap items-center gap-2">
        {/* The hidden separators make the chips read as one sentence: "Story · New, Idea → Active". */}
        <span
          data-testid={ids.transitionLabel}
          className="flex min-w-0 flex-wrap items-center gap-2"
        >
          <span className="text-[length:var(--text-sm)] font-semibold text-ink">
            {TRANSITION_TYPE_LABELS[transition.type] ?? transition.type}
          </span>
          <span className="sr-only"> · </span>
          {froms.length === 0 ? <StateChip name="Any state" /> : null}
          {froms.map((from, index) => (
            <Fragment key={from.stateId}>
              {index === 0 ? null : <span className="sr-only">, </span>}
              {chip(from)}
            </Fragment>
          ))}
          <span className="sr-only"> </span>
          <span className="text-ink">→</span>
          <span className="sr-only"> </span>
          {chip(transition.to)}
        </span>
        {invalid === null ? null : (
          <span
            data-testid={ids.transitionInvalid}
            title={invalid}
            className="rounded-control border border-caution px-1.5 text-[length:var(--text-xs)] text-caution"
          >
            Invalid
          </span>
        )}
        {touch ? null : buttons}
      </div>
      {removedNote === null ? null : (
        <p
          data-testid={ids.transitionFromRemoved}
          className="m-0 text-[length:var(--text-xs)] text-caution"
        >
          {removedNote}
        </p>
      )}
      {invalid === null ? null : (
        <p
          data-testid={ids.transitionInvalidReason}
          className="m-0 text-[length:var(--text-xs)] text-caution"
        >
          {invalid}. It never fires. Delete it, or add a state with that name back.
        </p>
      )}
      {touch ? <div className="flex">{buttons}</div> : null}
      <p
        data-testid={ids.transitionSummary}
        className="m-0 truncate text-[length:var(--text-sm)] text-ink-muted"
      >
        {actionSummary(transition)}
      </p>
      {/* The action editor is wider than a phone: it scrolls inside its row. */}
      <div className="min-w-0 overflow-x-auto">{actions}</div>
    </div>
  );
}

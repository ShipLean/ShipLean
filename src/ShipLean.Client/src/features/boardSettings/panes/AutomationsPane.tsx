import type { BoardSettingsJson, TransitionJson } from '@shiplean/core/api/persisted';
import type { PaneProps } from '../../../components/SettingsDialog/types';
import type { BoardSettingsContext } from '../panes';
import { boardSettingsTestIds as ids } from '../testIds';
import { ActionEditor } from './automations/ActionEditor';
import { useAgentConnections } from './automations/useAgentConnections';
import { AddTransitionForm } from './automations/AddTransitionForm';
import { TransitionRow } from './automations/TransitionRow';
import {
  invalidReason,
  liveStatesOf,
  refusalFor,
  removedFromNote,
  transitionTypesFor,
  withFroms,
  written,
} from './automations/transitionEdits';

/** Stories and Features boards: the state transitions that send an item to an agent. Invalid ones are kept, flagged and never fire. */
export function AutomationsPane({
  draft,
  onChange,
  readOnly,
  context,
}: PaneProps<BoardSettingsJson, BoardSettingsContext>) {
  const types = transitionTypesFor(context.level);
  const connections = useAgentConnections(context.projectId);
  // Every change writes froms, so an older document's transitions get theirs with the first one.
  const setTransitions = (next: TransitionJson[]) =>
    onChange({ ...draft, transitions: next.map(written) });
  const setTransition = (next: TransitionJson) =>
    setTransitions(draft.transitions.map((t) => (t.id === next.id ? next : t)));
  // Takes the live states chosen for a row's From; a removed one goes away with the change.
  const changeFrom = (transition: TransitionJson, fromIds: string[]) => {
    const froms = liveStatesOf(context.states, transition.type)
      .filter((s) => fromIds.includes(s.id))
      .map((s) => ({ stateId: s.id, name: s.name }));
    const { type, to, id } = transition;
    const refused = refusalFor(draft.transitions, type, froms, to, id);
    if (refused === null) setTransition(withFroms(transition, froms));
    return refused;
  };
  if (types.length === 0) {
    return (
      <div data-testid={ids.automationsPane}>
        <p data-testid={ids.automationsNotStored} className="m-0 text-ink-muted">
          This board has no automations.
        </p>
      </div>
    );
  }
  return (
    <div
      data-testid={ids.automationsPane}
      className="grid grid-cols-[minmax(0,1fr)] content-start gap-3"
    >
      <p className="m-0 text-[length:var(--text-xs)] text-ink-muted">
        A transition fires when a person moves an item from one of its From states to its To state.
        While its agent runs, the item's state is locked. The agent can name the next state when it
        finishes.
      </p>
      <AddTransitionForm
        types={types}
        states={context.states}
        transitions={draft.transitions}
        readOnly={readOnly}
        onAdd={(next) => setTransitions([...draft.transitions, next])}
      />
      {draft.transitions.length === 0 ? (
        <p data-testid={ids.automationsEmpty} className="m-0 text-ink-muted">
          No transitions yet. A transition names a state change, such as New to Active. When a
          person moves an item that way, its Send to agent actions run with the prompt you write.
        </p>
      ) : null}
      {draft.transitions.map((transition) => (
        <TransitionRow
          key={transition.id}
          transition={transition}
          states={liveStatesOf(context.states, transition.type)}
          invalid={invalidReason(transition, context.states)}
          removedNote={removedFromNote(transition, context.states)}
          readOnly={readOnly}
          actions={
            <ActionEditor
              transition={transition}
              connections={connections}
              readOnly={readOnly}
              onChange={setTransition}
            />
          }
          onChangeFrom={(fromIds) => changeFrom(transition, fromIds)}
          onDelete={() => setTransitions(draft.transitions.filter((t) => t.id !== transition.id))}
        />
      ))}
    </div>
  );
}

import type { BoardLevel, BoardTypeStatesDto } from '@shiplean/core/api/boards';
import type { StateRefJson, TransitionJson } from '@shiplean/core/api/persisted';
import { WORK_ITEM_TYPE_IDS, type StateRef, type WorkItemTypeId } from '@shiplean/core/api/refs';
import { isStoryLevel, typeName } from '@shiplean/core/api/workItemTypes';

/** Transition types are labelled by their display name, except a story, which reads "Story" in a transition. */
export const TRANSITION_TYPE_LABELS: Partial<Record<WorkItemTypeId, string>> = {
  ...Object.fromEntries(WORK_ITEM_TYPE_IDS.filter(isStoryLevel).map((t) => [t, typeName(t)])),
  story: 'Story',
  feature: 'Feature',
};

/** The types a board of this level may define transitions for: the server refuses any other. */
export function transitionTypesFor(level: BoardLevel): WorkItemTypeId[] {
  if (level === 'stories') return WORK_ITEM_TYPE_IDS.filter(isStoryLevel);
  if (level === 'features') return ['feature'];
  return [];
}

export const newTransitionId = () => `tr-${crypto.randomUUID().slice(0, 8)}`;
export const newActionId = () => `act-${crypto.randomUUID().slice(0, 8)}`;

/** The states of one type a transition can name: every one in context.states (the server already left out archived ones), in state order. */
export function liveStatesOf(states: BoardTypeStatesDto[], type: WorkItemTypeId): StateRef[] {
  const entry = states.find((s) => s.type === type);
  return entry?.states ?? [];
}

/** Every From state of a transition, none for Any state. A document without froms is read as [from]. */
export function fromsOf(transition: TransitionJson): StateRefJson[] {
  return transition.froms ?? (transition.from === null ? [] : [transition.from]);
}

/** The transition with these From states, written as the server wants: froms always, and from the first of them. */
export function withFroms(transition: TransitionJson, froms: StateRefJson[]): TransitionJson {
  return { ...transition, from: froms[0] ?? null, froms };
}

/** An older document's transition gets its froms list; any other is returned as it is. */
export function written(transition: TransitionJson): TransitionJson {
  return transition.froms ? transition : withFroms(transition, fromsOf(transition));
}

/** Why a transition can't fire ("Idea was removed"): its To is gone, or every From is. Null while it can still fire. */
export function invalidReason(
  transition: TransitionJson,
  states: BoardTypeStatesDto[],
): string | null {
  const live = new Set(liveStatesOf(states, transition.type).map((s) => s.id));
  const isGone = (ref: StateRefJson) => !live.has(ref.stateId);
  const froms = fromsOf(transition);
  if (!isGone(transition.to) && (froms.length === 0 || !froms.every(isGone))) return null;
  const names = [...new Set([...froms, transition.to].filter(isGone).map((ref) => ref.name))];
  return `${listed(names)} ${names.length === 1 ? 'was' : 'were'} removed`;
}

/** What to say when some From states were removed and the transition still fires from the others, or null. */
export function removedFromNote(
  transition: TransitionJson,
  states: BoardTypeStatesDto[],
): string | null {
  if (invalidReason(transition, states) !== null) return null;
  const live = new Set(liveStatesOf(states, transition.type).map((s) => s.id));
  const froms = fromsOf(transition);
  const gone = froms.filter((f) => !live.has(f.stateId)).map((f) => f.name);
  if (gone.length === 0) return null;
  const others = froms.filter((f) => live.has(f.stateId)).map((f) => f.name);
  return `${listed(gone)} ${gone.length === 1 ? 'was' : 'were'} removed. It still fires from ${listed(others)}.`;
}

// "New", "New and Idea", "New, Idea and Active".
function listed(names: string[]): string {
  const last = names.at(-1) ?? '';
  return names.length > 1 ? `${names.slice(0, -1).join(', ')} and ${last}` : last;
}

export function fromNames(transition: TransitionJson): string {
  const froms = fromsOf(transition);
  return froms.length === 0 ? 'Any state' : froms.map((f) => f.name).join(', ');
}

export function transitionLabel(transition: TransitionJson): string {
  const type = TRANSITION_TYPE_LABELS[transition.type] ?? transition.type;
  return `${type} · ${fromNames(transition)} → ${transition.to.name}`;
}

/** One line per transition on what it does: the first action's prompt, or that it has none yet. */
export function actionSummary(transition: TransitionJson): string {
  if (transition.actions.length === 0) return 'No actions';
  return transition.actions
    .map((action) => {
      const firstLine = action.prompt.trim().split('\n')[0] ?? '';
      const prompt = firstLine === '' ? 'no prompt yet' : firstLine;
      return `Send to agent: ${prompt}`;
    })
    .join(' · ');
}

/**
 * Why these From states can't go to this To, or null: another transition of the type already goes there from one of
 * them. Any state clashes only with Any state. selfId is the transition being changed.
 */
export function refusalFor(
  transitions: TransitionJson[],
  type: WorkItemTypeId,
  froms: StateRefJson[],
  to: StateRefJson,
  selfId?: string,
): string | null {
  const others = transitions.filter(
    (t) => t.id !== selfId && t.type === type && t.to.stateId === to.stateId,
  );
  const refused = (name: string) => `${name} → ${to.name} is already in another transition.`;
  if (froms.length === 0) {
    return others.some((t) => fromsOf(t).length === 0) ? refused('Any state') : null;
  }
  const taken = new Set(others.flatMap((t) => fromsOf(t).map((f) => f.stateId)));
  const clash = froms.find((f) => taken.has(f.stateId));
  return clash === undefined ? null : refused(clash.name);
}

/** A new transition starts with one empty Send to agent action: the server wants at least one. */
export function newTransition(
  type: WorkItemTypeId,
  froms: StateRefJson[],
  to: StateRefJson,
): TransitionJson {
  return {
    id: newTransitionId(),
    type,
    from: froms[0] ?? null,
    froms,
    to,
    actions: [{ id: newActionId(), kind: 'agent', prompt: '', connectionId: null }],
  };
}

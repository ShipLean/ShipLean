import type { BoardLevel, BoardSettingsDto } from '@shiplean/core/api/boards';
import type { BoardSettingsJson, TransitionJson } from '@shiplean/core/api/persisted';

// Stubs for the component tests of the board settings dialogs (page.route answers; nothing here is production code).
export const BOARD_ID = '00000000-0000-4000-8000-0000000000b1';
export const TASKBOARD_ID = '00000000-0000-4000-8000-0000000000b2';
export const PROJECT_ID = '00000000-0000-4000-8000-0000000000a1';

export function emptySettings(): BoardSettingsJson {
  return {
    columns: [],
    swimlanes: [],
    cardFields: [],
    styleRules: [],
    tagColours: [],
    annotations: { tasks: true, stories: true, bugs: true, features: true },
    cardReordering: null,
    transitions: [],
  };
}

export function boardSettingsDto(overrides: Partial<BoardSettingsDto> = {}): BoardSettingsDto {
  return {
    id: BOARD_ID,
    projectId: PROJECT_ID,
    level: 'stories',
    settings: emptySettings(),
    updatedAt: '2026-10-24T00:00:00Z',
    states: [],
    warnings: [],
    ...overrides,
  };
}

// The Automations tab's sample: states per type, transitions and the project's agent connections.
export const story = {
  new: { id: 's-new', name: 'New', category: 'proposed' },
  idea: { id: 's-idea', name: 'Idea', category: 'proposed' },
  active: { id: 's-active', name: 'Active', category: 'inProgress' },
  dropped: { id: 's-dropped', name: 'Dropped', category: 'removed' },
} as const;
const bug = {
  new: { id: 'b-new', name: 'New', category: 'proposed' },
  active: { id: 'b-active', name: 'Active', category: 'inProgress' },
} as const;
const actionItem = {
  new: { id: 'a-new', name: 'New', category: 'proposed' },
  active: { id: 'a-active', name: 'Active', category: 'inProgress' },
} as const;

export const toRef = (s: { id: string; name: string }) => ({ stateId: s.id, name: s.name });

/** A transition as a document saved before From could name several states: no froms. */
export const transition = (
  id: string,
  from: { id: string; name: string } | null,
  to: { id: string; name: string },
  prompt = '',
): TransitionJson => ({
  id,
  type: 'story',
  from: from === null ? null : toRef(from),
  to: toRef(to),
  actions: [{ id: `${id}-a`, kind: 'agent', prompt, connectionId: null }],
});

export const severalFroms = (
  id: string,
  froms: { id: string; name: string }[],
  to: { id: string; name: string },
  prompt = '',
): TransitionJson => ({
  ...transition(id, froms[0] ?? null, to, prompt),
  froms: froms.map(toRef),
});

export function automationsBoard(
  level: BoardLevel,
  transitions: TransitionJson[] = [],
): BoardSettingsDto {
  return boardSettingsDto({
    level,
    states: [
      { type: 'story', states: Object.values(story) },
      { type: 'bug', states: Object.values(bug) },
      { type: 'action', states: Object.values(actionItem) },
      { type: 'feature', states: [story.new, story.idea, story.active] },
    ],
    settings: { ...emptySettings(), transitions },
  });
}

/** A Stories board with these story states, ids s0, s1 and so on. */
export function storyStates(names: string[]) {
  return names.map((name, index) => ({ id: `s${index}`, name, category: 'proposed' as const }));
}

export function boardWithStoryStates(
  states: ReturnType<typeof storyStates>,
  transitions: TransitionJson[],
): BoardSettingsDto {
  return boardSettingsDto({
    states: [{ type: 'story', states }],
    settings: { ...emptySettings(), transitions },
  });
}

export const CONN_A = '00000000-0000-4000-8000-0000000000c1';
export const CONN_B = '00000000-0000-4000-8000-0000000000c2';

export const projectSettings = {
  general: {
    agentConnectionId: CONN_A,
    agentConnections: [
      { id: CONN_A, name: 'Home agent', archived: false },
      { id: CONN_B, name: 'Cloud agent', archived: false },
    ],
  },
};

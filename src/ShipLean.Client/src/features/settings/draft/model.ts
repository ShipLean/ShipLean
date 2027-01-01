import type { EstimateUnit } from '@shiplean/core/api/estimates';
import type {
  ProjectForecastSettings,
  ProjectRole,
  ProjectSettingsDto,
  ProjectSettingsPut,
  SprintNaming,
  StateChanges,
  StateDto,
} from '@shiplean/core/api/projects';
import type { UserRef, WorkItemTypeId } from '@shiplean/core/api/refs';
import { STATE_TAB_TYPES, TYPE_LABELS } from '../states/categories';
import { rebaseStates, removeLabel, rowsOf, typeProblems } from '../states/stateModel';

export type DraftTab = 'general' | 'states' | 'members' | 'sprints' | 'rituals';

export interface DraftMember {
  email: string;
  user: UserRef;
  role: ProjectRole;
  /** Staged for removal: shown struck through with Undo, left out of the save. */
  removed: boolean;
  /** Added in this draft and not saved yet: Remove drops the row instead of striking it through. */
  fresh: boolean;
}

/** Every tab's edits as one draft; text fields stay text until saved. States are staged by the States tab. */
export interface SettingsDraft {
  name: string;
  description: string;
  /** ISO weekdays, ascending. */
  workingDays: number[];
  /** The chosen agent connection's id; empty for none. */
  agentConnectionId: string;
  repoUrl: string;
  /** Empty means the default, main. */
  repoBaseBranch: string;
  /** One folder per line, as typed. */
  uiSourceFolders: string;
  /** ISO code of the country whose public holidays the project skips; empty for None. */
  holidayCountry: string;
  /** Severity 1 (critical) to 4 (low) to its weight, as typed; each must be a whole number of at least 1. */
  bugSeverityWeights: Record<SeverityKey, string>;
  meetingsEnabled: boolean;
  designEnabled: boolean;
  designReviewEnabled: boolean;
  ritualsEnabled: boolean;
  sprintsEnabled: boolean;
  findingsEnabled: boolean;
  /** The name the project's app sends with its findings; empty when none is saved. */
  findingsAppName: string;
  members: DraftMember[];
  velocityWindow: string;
  velocityOverride: string;
  /** How the next default sprint name is made; existing sprints keep theirs. */
  sprintNaming: SprintNaming;
  estimateUnit: EstimateUnit;
  states: StateChanges;
}

export const SEVERITY_KEYS = ['1', '2', '3', '4'] as const;
export type SeverityKey = (typeof SEVERITY_KEYS)[number];

/** A state row's name is `state-<id>`; a type's picker button, which a type-wide problem points at, is `stateType-<type>`. */
export type DraftField =
  | 'name'
  | 'workingDays'
  | 'agentConnectionId'
  | 'repoUrl'
  | 'repoBaseBranch'
  | 'holidayCountry'
  | 'designReviewEnabled'
  | 'ritualsEnabled'
  | 'findingsAppName'
  | `bugSeverityWeight-${SeverityKey}`
  | 'velocityWindow'
  | 'velocityOverride'
  | `state-${string}`
  | `stateType-${WorkItemTypeId}`;

export interface FieldError {
  tab: DraftTab;
  field: DraftField;
  message: string;
  /** The work item type a States tab error is about. */
  type?: WorkItemTypeId;
}

export interface Change {
  tab: DraftTab;
  label: string;
  /** The member a members-tab change is about. */
  memberId?: string;
}

const noStateChanges = (): StateChanges => ({ add: [], update: [], reorder: [], remove: [] });

export function toDraft(settings: ProjectSettingsDto): SettingsDraft {
  return {
    name: settings.general.name,
    description: settings.general.description,
    workingDays: [...settings.general.workingDays].sort((a, b) => a - b),
    agentConnectionId: settings.general.agentConnectionId ?? '',
    repoUrl: settings.general.repoUrl ?? '',
    repoBaseBranch: settings.general.repoBaseBranch ?? '',
    // A server from before this field, met during a rolling deploy, sends none.
    uiSourceFolders: (settings.general.uiSourceFolders ?? []).join('\n'),
    holidayCountry: settings.general.holidayCountry ?? '',
    bugSeverityWeights: {
      '1': String(settings.general.bugSeverityWeights['1']),
      '2': String(settings.general.bugSeverityWeights['2']),
      '3': String(settings.general.bugSeverityWeights['3']),
      '4': String(settings.general.bugSeverityWeights['4']),
    },
    meetingsEnabled: settings.general.meetingsEnabled,
    designEnabled: settings.general.designEnabled,
    designReviewEnabled: settings.general.designReviewEnabled,
    ritualsEnabled: settings.general.ritualsEnabled,
    // A server from before this field, met during a rolling deploy, sends none.
    sprintsEnabled: settings.general.sprintsEnabled !== false,
    findingsEnabled: settings.general.findingsEnabled,
    findingsAppName: settings.general.findingsAppName ?? '',
    members: settings.members.map((m) => ({
      email: m.email,
      user: m.user,
      role: m.role,
      removed: false,
      fresh: false,
    })),
    velocityWindow: String(settings.sprints.velocityWindow),
    velocityOverride:
      settings.sprints.velocityOverride === null ? '' : String(settings.sprints.velocityOverride),
    sprintNaming: settings.sprints.sprintNaming ?? 'number',
    estimateUnit: settings.sprints.estimateUnit ?? 'points',
    states: noStateChanges(),
  };
}

/**
 * The app name a project gets when Findings is turned on without one, as the server makes it: the project's name
 * without control characters, cut to 60, never in the middle of a surrogate pair.
 */
export function appNameFrom(projectName: string): string {
  const name = projectName.replace(/\p{Cc}/gu, '').trim();
  const cut = name.slice(0, 60);
  // A lone high surrogate is what a cut through a pair leaves at the end.
  return cut.replace(/[\uD800-\uDBFF]$/, '').trimEnd();
}

const OVERRIDE_PATTERN = /^\d+(\.\d{1,2})?$/;
const WINDOW_PATTERN = /^\d+$/;

function parseWindow(text: string): number | undefined {
  const trimmed = text.trim();
  return WINDOW_PATTERN.test(trimmed) && Number(trimmed) >= 1 ? Number(trimmed) : undefined;
}

function parseOverride(text: string): number | null | undefined {
  const trimmed = text.trim();
  if (trimmed === '') return null;
  return OVERRIDE_PATTERN.test(trimmed) ? Number(trimmed) : undefined;
}

export interface ParsedDraft {
  velocityWindow: number;
  velocityOverride: number | null;
  bugSeverityWeights: Record<SeverityKey, number>;
}

/**
 * The draft with another estimate unit picked. In tokens the velocity fields are off screen and saved as they stand, so
 * a value the server would refuse goes back to the saved one: nobody could see it to fix it.
 */
export function pickUnit(
  draft: SettingsDraft,
  estimateUnit: EstimateUnit,
  saved: Pick<ProjectForecastSettings, 'velocityWindow' | 'velocityOverride'>,
): SettingsDraft {
  if (estimateUnit === 'points') return { ...draft, estimateUnit };
  return {
    ...draft,
    estimateUnit,
    velocityWindow:
      parseWindow(draft.velocityWindow) === undefined
        ? String(saved.velocityWindow)
        : draft.velocityWindow,
    velocityOverride:
      parseOverride(draft.velocityOverride) === undefined
        ? String(saved.velocityOverride ?? '')
        : draft.velocityOverride,
  };
}

/** The rules the server enforces on the tabs this draft owns, so Save can jump to the field before sending anything. */
export function parse(
  draft: SettingsDraft,
  states: StateDto[],
): { errors: FieldError[] } | { parsed: ParsedDraft } {
  const errors: FieldError[] = [];
  if (draft.name.trim() === '') {
    errors.push({ tab: 'general', field: 'name', message: 'A project needs a name.' });
  }
  if (draft.workingDays.length === 0) {
    errors.push({
      tab: 'general',
      field: 'workingDays',
      message: 'Pick at least one working day.',
    });
  }
  const velocityWindow = parseWindow(draft.velocityWindow);
  if (velocityWindow === undefined) {
    errors.push({
      tab: 'sprints',
      field: 'velocityWindow',
      message: 'The velocity window is a whole number of sprints, at least 1.',
    });
  }
  const velocityOverride = parseOverride(draft.velocityOverride);
  if (velocityOverride === undefined) {
    errors.push({
      tab: 'sprints',
      field: 'velocityOverride',
      message: 'The override is zero or more points, with at most two decimal places.',
    });
  }
  const weights = SEVERITY_KEYS.map(
    (key) => [key, parseWindow(draft.bugSeverityWeights[key])] as const,
  );
  for (const [key, weight] of weights) {
    if (weight === undefined) {
      errors.push({
        tab: 'general',
        field: `bugSeverityWeight-${key}`,
        message: 'A weight is a whole number, at least 1.',
      });
    }
  }
  errors.push(...stateErrors(states, draft.states));
  if (velocityWindow === undefined || velocityOverride === undefined || errors.length > 0) {
    return { errors };
  }
  return {
    parsed: {
      velocityWindow,
      velocityOverride,
      bugSeverityWeights: {
        '1': weights[0][1]!,
        '2': weights[1][1]!,
        '3': weights[2][1]!,
        '4': weights[3][1]!,
      },
    },
  };
}

/** What the server refuses on each type's list: a blank or repeated name (at the row), no Proposed or Completed state (at the type). */
function stateErrors(states: StateDto[], changes: StateChanges): FieldError[] {
  return STATE_TAB_TYPES.flatMap((type) => {
    const { rowErrors, typeError } = typeProblems(rowsOf(states, changes, type));
    const rows = [...rowErrors].map(([id, message]): FieldError => ({
      tab: 'states',
      field: `state-${id}`,
      message,
      type,
    }));
    return typeError === undefined
      ? rows
      : [...rows, { tab: 'states', field: `stateType-${type}`, message: typeError, type }];
  });
}

export function validate(draft: SettingsDraft, states: StateDto[]): FieldError[] {
  const result = parse(draft, states);
  return 'errors' in result ? result.errors : [];
}

/**
 * The body of the one save, from the values `parse` accepted. The estimate unit is sent only when it differs from the
 * saved one, so a page opened before someone else's switch doesn't undo it.
 */
export function toPut(
  draft: SettingsDraft,
  parsed: ParsedDraft,
  savedUnit: EstimateUnit,
): ProjectSettingsPut {
  return {
    general: {
      name: draft.name.trim(),
      description: draft.description,
      workingDays: draft.workingDays,
      agentConnectionId: draft.agentConnectionId === '' ? null : draft.agentConnectionId,
      repoUrl: draft.repoUrl.trim() === '' ? null : draft.repoUrl.trim(),
      repoBaseBranch: draft.repoBaseBranch.trim() === '' ? null : draft.repoBaseBranch.trim(),
      holidayCountry: draft.holidayCountry === '' ? null : draft.holidayCountry,
      bugSeverityWeights: parsed.bugSeverityWeights,
      meetingsEnabled: draft.meetingsEnabled,
      designEnabled: draft.designEnabled,
      designReviewEnabled: draft.designReviewEnabled,
      ritualsEnabled: draft.ritualsEnabled,
      sprintsEnabled: draft.sprintsEnabled,
      findingsEnabled: draft.findingsEnabled,
      // Null keeps the saved name; with none saved, the server takes the project's.
      findingsAppName: draft.findingsAppName.trim() === '' ? null : draft.findingsAppName.trim(),
      uiSourceFolders: draft.uiSourceFolders
        .split('\n')
        .map((line) => line.trim())
        .filter((line) => line !== ''),
    },
    members: draft.members.filter((m) => !m.removed).map((m) => ({ email: m.email, role: m.role })),
    sprints: {
      velocityWindow: parsed.velocityWindow,
      velocityOverride: parsed.velocityOverride,
      sprintNaming: draft.sprintNaming,
      ...(draft.estimateUnit === savedUnit ? {} : { estimateUnit: draft.estimateUnit }),
    },
    states: draft.states,
  };
}

/**
 * A teammate saved while this draft had edits: their document becomes the base, and only this user's own edits are
 * replayed on top (changed fields, member adds, removes and role changes by user id, the staged state changes).
 */
export function rebase(
  latest: ProjectSettingsDto,
  base: SettingsDraft,
  draft: SettingsDraft,
  baseStates: StateDto[],
): { base: SettingsDraft; draft: SettingsDraft } {
  const next = toDraft(latest);
  const mine = <K extends keyof SettingsDraft>(key: K): SettingsDraft[K] =>
    JSON.stringify(base[key]) === JSON.stringify(draft[key]) ? next[key] : draft[key];
  const members = next.members.map((row) => {
    const was = base.members.find((m) => m.user.id === row.user.id);
    const now = draft.members.find((m) => m.user.id === row.user.id);
    if (was === undefined || now === undefined) return row;
    return {
      ...row,
      removed: now.removed,
      role: was.role === now.role ? row.role : now.role,
    };
  });
  for (const added of draft.members) {
    if (!base.members.some((m) => m.user.id === added.user.id)) {
      if (!members.some((m) => m.user.id === added.user.id)) members.push(added);
    }
  }
  const replayed: SettingsDraft = {
    name: mine('name'),
    description: mine('description'),
    workingDays: mine('workingDays'),
    agentConnectionId: mine('agentConnectionId'),
    repoUrl: mine('repoUrl'),
    repoBaseBranch: mine('repoBaseBranch'),
    uiSourceFolders: mine('uiSourceFolders'),
    holidayCountry: mine('holidayCountry'),
    bugSeverityWeights: mine('bugSeverityWeights'),
    meetingsEnabled: mine('meetingsEnabled'),
    designEnabled: mine('designEnabled'),
    designReviewEnabled: mine('designReviewEnabled'),
    ritualsEnabled: mine('ritualsEnabled'),
    sprintsEnabled: mine('sprintsEnabled'),
    findingsEnabled: mine('findingsEnabled'),
    // With Findings off the name's field is hidden, so it goes back as it was saved.
    findingsAppName: mine('findingsEnabled') ? mine('findingsAppName') : next.findingsAppName,
    // With sprints saved as off the Sprints & forecast tab is gone, so its values go back as they were saved.
    velocityWindow: next.sprintsEnabled ? mine('velocityWindow') : next.velocityWindow,
    velocityOverride: next.sprintsEnabled ? mine('velocityOverride') : next.velocityOverride,
    sprintNaming: next.sprintsEnabled ? mine('sprintNaming') : next.sprintNaming,
    estimateUnit: mine('estimateUnit'),
    members,
    states: rebaseStates(latest.states, baseStates, draft.states),
  };
  // A switch to tokens hides the velocity fields, so a value nobody could fix is put back, as picking tokens does.
  return { base: next, draft: pickUnit(replayed, replayed.estimateUnit, latest.sprints) };
}

/** Every difference from the saved draft, one entry each, for the count and the tab dots. */
export function changesBetween(
  base: SettingsDraft,
  draft: SettingsDraft,
  states: StateDto[],
): Change[] {
  const changes: Change[] = [];
  if (base.name !== draft.name) changes.push({ tab: 'general', label: 'Name' });
  if (base.description !== draft.description)
    changes.push({ tab: 'general', label: 'Description' });
  if (base.workingDays.join() !== draft.workingDays.join()) {
    changes.push({ tab: 'general', label: 'Working days' });
  }
  if (base.agentConnectionId !== draft.agentConnectionId) {
    changes.push({ tab: 'general', label: 'Agent connection' });
  }
  if (base.repoUrl !== draft.repoUrl) changes.push({ tab: 'general', label: 'Repository' });
  if (base.repoBaseBranch !== draft.repoBaseBranch) {
    changes.push({ tab: 'general', label: 'Base branch' });
  }
  if (base.uiSourceFolders !== draft.uiSourceFolders) {
    changes.push({ tab: 'general', label: 'UI source folders' });
  }
  if (base.holidayCountry !== draft.holidayCountry) {
    changes.push({ tab: 'general', label: 'Public holidays' });
  }
  if (JSON.stringify(base.bugSeverityWeights) !== JSON.stringify(draft.bugSeverityWeights)) {
    changes.push({ tab: 'general', label: 'Bug severity weights' });
  }
  if (base.meetingsEnabled !== draft.meetingsEnabled) {
    changes.push({ tab: 'general', label: 'Meetings' });
  }
  if (base.designEnabled !== draft.designEnabled) {
    changes.push({ tab: 'general', label: 'Design' });
  }
  if (base.designReviewEnabled !== draft.designReviewEnabled) {
    changes.push({ tab: 'general', label: 'Design review' });
  }
  if (base.findingsEnabled !== draft.findingsEnabled) {
    changes.push({ tab: 'general', label: 'Findings' });
  }
  if (base.findingsAppName !== draft.findingsAppName) {
    changes.push({ tab: 'general', label: 'App name' });
  }
  if (base.sprintsEnabled !== draft.sprintsEnabled) {
    changes.push({ tab: 'general', label: 'Sprints' });
  }
  if (base.ritualsEnabled !== draft.ritualsEnabled) {
    changes.push({ tab: 'rituals', label: 'Rituals' });
  }
  for (const member of draft.members) {
    const saved = base.members.find((m) => m.user.id === member.user.id);
    const memberId = member.user.id;
    if (saved === undefined) {
      changes.push({ tab: 'members', label: `Add ${member.email}`, memberId });
    } else if (member.removed) {
      changes.push({ tab: 'members', label: `Remove ${member.email}`, memberId });
    } else if (saved.role !== member.role) {
      changes.push({ tab: 'members', label: `Role of ${member.email}`, memberId });
    }
  }
  if (base.velocityWindow !== draft.velocityWindow) {
    changes.push({ tab: 'sprints', label: 'Velocity window' });
  }
  if (base.velocityOverride !== draft.velocityOverride) {
    changes.push({ tab: 'sprints', label: 'Velocity override' });
  }
  if (base.sprintNaming !== draft.sprintNaming) {
    changes.push({ tab: 'sprints', label: 'Sprint naming' });
  }
  if (base.estimateUnit !== draft.estimateUnit) {
    changes.push({ tab: 'general', label: 'Estimates' });
  }
  const { add, update, reorder, remove } = draft.states;
  for (const state of add) changes.push({ tab: 'states', label: `Add state ${state.name}` });
  for (const state of update) changes.push({ tab: 'states', label: `Edit state ${state.name}` });
  for (const order of reorder)
    changes.push({ tab: 'states', label: `Reorder ${TYPE_LABELS[order.type]} states` });
  for (const state of remove) {
    changes.push({ tab: 'states', label: removeLabel(states, draft.states, state.stateId) });
  }
  return changes;
}

/** Whether two saved documents differ in anything but how many items sit in each state (those refresh on work item events). */
export function sameSettings(a: ProjectSettingsDto, b: ProjectSettingsDto): boolean {
  const flat = (s: ProjectSettingsDto) =>
    JSON.stringify({
      ...s,
      states: s.states.map((x) => [x.id, x.type, x.name, x.category, x.order]),
    });
  return flat(a) === flat(b);
}

// Rituals: prompts a project runs on an agent on a schedule. C#: ShipLean.Contracts.Rituals. Nothing is omitted on the wire:
// absent values are null and lists are []. Labels people read are built on the server in the viewer's zone; the client never
// formats a date. A project with Rituals off refuses every call here with 403.
import type { AgentSessionDto } from './agentSessions';
import { api } from './client';

/** What the schedule picker holds (C#: RitualScheduleKind). */
export type RitualScheduleKind = 'everyDay' | 'daysOfWeek' | 'monthly' | 'everyHours' | 'custom';

/**
 * The picker's value (C#: RitualSchedule). `time` ("HH:mm") is in the person's zone. `days`: 0 Sunday to 6 Saturday.
 * `dayOfMonth`: 1 to 27. `everyHours`: 1, 2, 3, 4, 6, 8 or 12. `cron` is only for `custom`, in UTC. A field a kind doesn't use is null.
 */
export interface RitualSchedule {
  kind: RitualScheduleKind;
  time: string | null;
  days: number[] | null;
  dayOfMonth: number | null;
  everyHours: number | null;
  cron: string | null;
}

/** A run's state. For a started run it comes from its session; otherwise it is the run's outcome. */
export type RitualRunState =
  | 'starting'
  | 'working'
  | 'needsInput'
  | 'completed'
  | 'failed'
  | 'stale'
  | 'canceled'
  | 'skipped'
  | 'blocked';

/** Why a run was skipped or blocked (C#: RitualRunReason). */
export type RitualRunReason =
  | 'stillRunning'
  | 'waitingForAnswer'
  | 'missed'
  | 'noConnection'
  | 'noRepository'
  | 'ritualsOff'
  | 'actorLeft';

export type RitualRunTrigger = 'schedule' | 'manual';

/** The newest run on the list. */
export interface RitualLastRunDto {
  id: string;
  state: RitualRunState;
  text: string;
  atLabel: string;
}

export interface RitualListItemDto {
  id: string;
  name: string;
  scheduleText: string;
  enabled: boolean;
  /** Null while the ritual is off. */
  nextDueAt: string | null;
  nextDueLabel: string | null;
  nextDueUtcLabel: string | null;
  /** Null before the first run. */
  lastRun: RitualLastRunDto | null;
}

export interface RitualListDto {
  /** The viewer is a project admin. */
  canManage: boolean;
  zoneLabel: string;
  /** The project has no live agent connection. */
  connectionMissing: boolean;
  rituals: RitualListItemDto[];
}

/** How many rituals need attention, for the mark on the menu item. A member's count is 0. */
export interface RitualMarkDto {
  count: number;
}

export interface RitualConnectionOption {
  id: string;
  name: string;
}

export interface RitualFormValues {
  id: string;
  name: string;
  prompt: string;
  schedule: RitualSchedule;
  /** Null: the project's connection. */
  connectionId: string | null;
  enabled: boolean;
}

/** `ritual` is null for a new one. */
export interface RitualFormDto {
  zoneLabel: string;
  defaultConnectionName: string | null;
  connections: RitualConnectionOption[];
  ritual: RitualFormValues | null;
}

export interface RitualPut {
  name: string;
  prompt: string;
  schedule: RitualSchedule;
  connectionId: string | null;
  enabled: boolean;
}

export interface RitualNextRunDto {
  at: string;
  label: string;
  utcLabel: string;
}

/** `cron` and `text` are null exactly when `error` is set. */
export interface RitualSchedulePreviewDto {
  error: string | null;
  cron: string | null;
  text: string | null;
  nextRuns: RitualNextRunDto[];
}

export interface RitualRunsAsDto {
  id: string;
  name: string;
  /** What a UserRef carries, for the avatar; they stay once the person left. */
  initials: string;
  avatarColour: string;
  photoUrl: string | null;
  /** False once the person left the project: scheduled runs are blocked. */
  isMember: boolean;
  savedLabel: string;
}

export interface RitualConnectionDto {
  name: string;
  isDefault: boolean;
}

export interface RitualDto {
  id: string;
  name: string;
  prompt: string;
  enabled: boolean;
  canManage: boolean;
  scheduleText: string;
  zoneLabel: string;
  /** The stored UTC cron. */
  cron: string;
  nextRuns: RitualNextRunDto[];
  runsAs: RitualRunsAsDto;
  connection: RitualConnectionDto;
  runCount: number;
  /** Null before the first run. */
  firstRunLabel: string | null;
}

export interface RitualRunDto {
  id: string;
  state: RitualRunState;
  reason: RitualRunReason | null;
  dueLabel: string;
  text: string;
  trigger: RitualRunTrigger;
  startedByLabel: string;
  tookLabel: string | null;
  /** A failed, stale or blocked run an admin has not opened. */
  unseen: boolean;
}

/** Newest first, 20 at a time; `nextBefore` goes back as `before`, null on the last page. */
export interface RitualRunsDto {
  runs: RitualRunDto[];
  nextBefore: string | null;
}

export interface RitualRunDetailDto {
  run: RitualRunDto;
  /** The agent's open question, when the run waits for an answer. */
  question: string | null;
  closingMessage: string | null;
  nextDueLabel: string | null;
  actsAsName: string;
  /** Null for a skipped or blocked run. */
  session: AgentSessionDto | null;
}

const base = (projectId: string) => `/api/projects/${encodeURIComponent(projectId)}/rituals`;
const one = (projectId: string, ritualId: string) =>
  `${base(projectId)}/${encodeURIComponent(ritualId)}`;
const runPath = (projectId: string, ritualId: string, runId: string) =>
  `${one(projectId, ritualId)}/runs/${encodeURIComponent(runId)}`;

/** GET api/projects/{projectId}/rituals. */
export const listRituals = (projectId: string) => api.get<RitualListDto>(base(projectId));

/** GET api/projects/{projectId}/rituals/mark. */
export const getRitualMark = (projectId: string) =>
  api.get<RitualMarkDto>(`${base(projectId)}/mark`);

/** GET api/projects/{projectId}/rituals/form; admin. Without an id `ritual` is null. */
export const getRitualForm = (projectId: string, ritualId?: string) =>
  api.get<RitualFormDto>(
    `${base(projectId)}/form${ritualId === undefined ? '' : `?ritualId=${encodeURIComponent(ritualId)}`}`,
  );

/** POST api/projects/{projectId}/rituals/schedule-preview; admin. */
export const previewRitualSchedule = (projectId: string, schedule: RitualSchedule) =>
  api.post<RitualSchedulePreviewDto>(`${base(projectId)}/schedule-preview`, { schedule });

/** POST api/projects/{projectId}/rituals; admin. */
export const createRitual = (projectId: string, body: RitualPut) =>
  api.post<{ id: string }>(base(projectId), body);

/** GET api/projects/{projectId}/rituals/{ritualId}. */
export const getRitual = (projectId: string, ritualId: string) =>
  api.get<RitualDto>(one(projectId, ritualId));

/** PUT api/projects/{projectId}/rituals/{ritualId}; admin. */
export const updateRitual = (projectId: string, ritualId: string, body: RitualPut) =>
  api.put<void>(one(projectId, ritualId), body);

/** PUT api/projects/{projectId}/rituals/{ritualId}/enabled; admin. */
export const setRitualEnabled = (projectId: string, ritualId: string, enabled: boolean) =>
  api.put<void>(`${one(projectId, ritualId)}/enabled`, { enabled });

/** POST .../run-now; admin. `conflict` while a run is live, `blocked` when it can't start, `rate_limited` within a minute of the last. */
export const runRitualNow = (projectId: string, ritualId: string) =>
  api.post<{ runId: string }>(`${one(projectId, ritualId)}/run-now`);

/** GET .../runs?before=. */
export const listRitualRuns = (projectId: string, ritualId: string, before?: string) =>
  api.get<RitualRunsDto>(
    `${one(projectId, ritualId)}/runs${before === undefined ? '' : `?before=${encodeURIComponent(before)}`}`,
  );

/** GET .../runs/{runId}. */
export const getRitualRun = (projectId: string, ritualId: string, runId: string) =>
  api.get<RitualRunDetailDto>(runPath(projectId, ritualId, runId));

/** POST .../runs/{runId}/seen; admin. Marks the run and every older run of the ritual as seen. */
export const markRitualRunSeen = (projectId: string, ritualId: string, runId: string) =>
  api.post<void>(`${runPath(projectId, ritualId, runId)}/seen`);

/** POST .../runs/{runId}/reply; admin. `conflict` when the run isn't waiting for an answer. */
export const replyToRitualRun = (
  projectId: string,
  ritualId: string,
  runId: string,
  text: string,
) => api.post<void>(`${runPath(projectId, ritualId, runId)}/reply`, { text });

/** POST .../runs/{runId}/stop; admin. `conflict` when the run isn't live. */
export const stopRitualRun = (projectId: string, ritualId: string, runId: string) =>
  api.post<void>(`${runPath(projectId, ritualId, runId)}/stop`);

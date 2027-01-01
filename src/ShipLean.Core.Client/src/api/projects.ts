// Projects, members, states and the instance. C#: ShipLean.Contracts.Projects and ShipLean.Contracts.Instance. Nothing is
// omitted: absent values are null.
import type { EstimateUnit } from './estimates';
import { api } from './client';
import type { SprintStatus, StateCategory, UserRef, WorkItemTypeId } from './refs';
import type { SprintCreate } from './sprints';
import type { UserStatus } from './users';

export const PROJECT_ROLES = ['member', 'admin'] as const;
export type ProjectRole = (typeof PROJECT_ROLES)[number];

export const KEY_CHECK_REASONS = ['taken', 'takenByAnotherProject', 'invalid'] as const;
export type KeyCheckReason = (typeof KEY_CHECK_REASONS)[number];

export const PROJECT_CREATIONS = ['everyone', 'admins'] as const;
export type ProjectCreation = (typeof PROJECT_CREATIONS)[number];

export interface ProjectSummaryDto {
  id: string;
  key: string;
  name: string;
  role: ProjectRole;
  memberCount: number;
  /** The caller is the project's only admin, so leaving is refused. */
  isOnlyAdmin: boolean;
  /** Meetings is turned on for the project (C#: ProjectSummaryDto.MeetingsEnabled). */
  meetingsEnabled: boolean;
  /** Design is turned on for the project (C#: ProjectSummaryDto.DesignEnabled). */
  designEnabled: boolean;
  /** Design review is on for the project: the effective value (Design on AND the review switch on), so it is false while Design is off (C#: ProjectSummaryDto.DesignReviewEnabled). */
  designReviewEnabled: boolean;
  /** Rituals is turned on for the project (C#: ProjectSummaryDto.RitualsEnabled). */
  ritualsEnabled: boolean;
  /** The project plans in sprints (C#: ProjectSummaryDto.SprintsEnabled). */
  sprintsEnabled: boolean;
  /** Findings is turned on for the project (C#: ProjectSummaryDto.FindingsEnabled). */
  findingsEnabled: boolean;
  estimateUnit?: EstimateUnit;
}

export interface ProjectDto {
  id: string;
  key: string;
  name: string;
  description: string;
  /** The caller's role. */
  role: ProjectRole;
  memberCount: number;
  /** ISO weekdays, 1 = Monday .. 7 = Sunday. */
  workingDays: number[];
  velocityWindow: number;
  velocityOverride: number | null;
  nextItemNumber: number;
  /** ISO code of the country whose public holidays the project skips; null means None. Always present on a read. */
  holidayCountry?: string | null;
  estimateUnit?: EstimateUnit;
}

export interface MemberDto {
  user: UserRef;
  email: string;
  role: ProjectRole;
  status: UserStatus;
}

export interface StateDto {
  id: string;
  type: WorkItemTypeId;
  name: string;
  category: StateCategory;
  order: number;
  itemCount: number;
}

/** A connection a project admin can pick; `archived` marks the project's own choice after it was archived. */
export interface AgentConnectionOption {
  id: string;
  name: string;
  archived: boolean;
}

export interface ProjectGeneralSettings {
  key: string;
  name: string;
  description: string;
  workingDays: number[];
  agentConnectionId: string | null;
  repoUrl: string | null;
  /** As saved: null means main. */
  repoBaseBranch: string | null;
  /** ISO code of the country whose public holidays the project skips; null means None. */
  holidayCountry: string | null;
  agentConnections: AgentConnectionOption[];
  /** A bug's severity (1 critical to 4 low) to its weight in Inspection's weighted escaping-bug count (SHIP-1398 item D16), keyed '1' to '4'. */
  bugSeverityWeights: Record<string, number>;
  /** Folders of user interface code, each a path from the repository root; empty by default. */
  uiSourceFolders: string[];
  /** The project's Meetings switch. */
  meetingsEnabled: boolean;
  /** The project's Design switch. */
  designEnabled: boolean;
  /** The project's design review switch. Inert while Design is off. */
  designReviewEnabled: boolean;
  /** The project's Rituals switch. Turning it on needs a live agent connection. */
  ritualsEnabled: boolean;
  /** The project's sprints switch. */
  sprintsEnabled: boolean;
  /** The project's Findings switch. */
  findingsEnabled: boolean;
  /** The name the project's app sends with its findings; null until one is saved. */
  findingsAppName: string | null;
}

/** How the project names the sprints it makes by default; changing it renames nothing. */
export type SprintNaming = 'yearQuarterNumber' | 'number';

export interface ProjectForecastSettings {
  velocityWindow: number;
  velocityOverride: number | null;
  /** Always present on a read; a save that leaves it out keeps the saved value. */
  sprintNaming?: SprintNaming;
  /** Always present on a read; a save that leaves it out keeps the saved value. */
  estimateUnit?: EstimateUnit;
}

/**
 * A sprint to close before sprints can be turned off: started, not closed, and still running by its dates or holding
 * unfinished items (C#: SprintToCloseDto).
 */
export interface SprintToCloseDto {
  id: string;
  name: string;
  status: SprintStatus;
}

export interface ProjectSettingsDto {
  general: ProjectGeneralSettings;
  members: MemberDto[];
  sprints: ProjectForecastSettings;
  states: StateDto[];
}

export interface ProjectGeneralPut {
  name: string;
  description: string;
  workingDays: number[];
  /** Null (or blank text) clears the agent fields and the holiday country (None). */
  agentConnectionId: string | null;
  repoUrl: string | null;
  repoBaseBranch: string | null;
  holidayCountry: string | null;
  /** Keys '1' to '4', each a whole number of at least 1. */
  bugSeverityWeights: Record<string, number>;
  /** Null (or left out) keeps the saved switch. */
  meetingsEnabled?: boolean | null;
  /** Null (or left out) keeps the saved switch. */
  designEnabled?: boolean | null;
  /** Null (or left out) keeps the saved switch. */
  designReviewEnabled?: boolean | null;
  /** Null (or left out) keeps the saved switch. */
  ritualsEnabled?: boolean | null;
  /** Null (or left out) keeps the saved switch. */
  sprintsEnabled?: boolean | null;
  /** Null (or left out) keeps the saved switch. */
  findingsEnabled?: boolean | null;
  /** Null (or left out, or blank) keeps the saved name. */
  findingsAppName?: string | null;
  /** Null (or left out) keeps the saved folders; an empty list clears them. */
  uiSourceFolders?: string[] | null;
}

export interface MemberPut {
  email: string;
  role: ProjectRole;
}

/** The settings page as saved: the full members list (a member left out is removed) and the States section's changes. */
export interface ProjectSettingsPut {
  general: ProjectGeneralPut;
  members: MemberPut[];
  sprints: ProjectForecastSettings;
  states: StateChanges;
}

export interface ProjectCreate {
  name: string;
  key: string;
  copyFromProjectId: string | null;
  memberEmails: string[];
  workingDays: number[];
  /** Null = no Sprint 1. */
  firstSprint: SprintCreate | null;
  /** False = the project plans without sprints, and `firstSprint` must be null. Null (or left out) is on. */
  sprintsEnabled?: boolean | null;
}

export interface KeyCheckDto {
  key: string;
  available: boolean;
  reason: KeyCheckReason | null;
  alternatives: string[];
}

/** The id is chosen by the client so reorder and remove in the same request can refer to the new state. */
export interface StateAdd {
  id: string;
  type: WorkItemTypeId;
  name: string;
  category: StateCategory;
  /** Marks the state issue intake files new issues in; defaults to false on the server. */
  isIntake?: boolean;
}

/** Rename and/or recategorise; the state keeps its id and items. */
export interface StateUpdate {
  stateId: string;
  name: string;
  category: StateCategory;
}

export interface StateReorder {
  type: WorkItemTypeId;
  stateIds: string[];
}

export interface StateRemove {
  stateId: string;
  targetStateId: string;
}

export interface StateChanges {
  add: StateAdd[];
  update: StateUpdate[];
  reorder: StateReorder[];
  remove: StateRemove[];
}

export interface InstanceSettingsDto {
  name: string;
  baseUrl: string;
  projectCreation: ProjectCreation;
}

export interface InstanceProjectDto {
  id: string;
  key: string;
  name: string;
  memberCount: number;
  admins: UserRef[];
  hasActiveAdmin: boolean;
  itemCount: number;
  yourRole: ProjectRole | null;
}

// GET /api/projects: the caller's projects, shared by both clients under one key.
export const projectsKey = ['projects'] as const;
export const listProjects = () => api.get<ProjectSummaryDto[]>('/api/projects');

// The built-in prompts, a project's custom versions of them, and every prompts route. C#: ShipLean.Contracts.Prompts.
// Round-tripped by prompts.test.ts over TestSupport/DtoFixtures/prompts. Labels are made by the server; the client formats nothing.
import { api } from './client';

/** The fourteen prompts, in stage order. */
export const PROMPT_KEYS = [
  'issueProposal',
  'work',
  'design',
  'guide',
  'planReviewer',
  'lead',
  'brief',
  'report',
  'codeReviewer',
  'fix',
  'retro',
  'retroAnalysis',
  'sprintDemo',
  'featureDemo',
] as const;
export type PromptKey = (typeof PROMPT_KEYS)[number];

export const PROMPT_STAGES = [
  'intake',
  'shape',
  'plan',
  'build',
  'review',
  'retro',
  'sprintDemo',
  'featureDemo',
] as const;
export type PromptStage = (typeof PROMPT_STAGES)[number];

export const PROMPT_STATUSES = ['builtIn', 'custom', 'builtInUpdated', 'usingBuiltIn'] as const;
export type PromptStatus = (typeof PROMPT_STATUSES)[number];

export const PROMPT_VERSION_SOURCES = ['editor', 'builtInUpdate', 'migrated', 'mcp'] as const;
export type PromptVersionSource = (typeof PROMPT_VERSION_SOURCES)[number];

export const PROMPT_LAYER_KINDS = [
  'serverInstructions',
  'prompt',
  'agentSections',
  'files',
  'waysOfWorking',
  'clientNotes',
] as const;
export type PromptLayerKind = (typeof PROMPT_LAYER_KINDS)[number];

/** A file of a prompt, as a save sends it. */
export interface PromptFile {
  name: string;
  text: string;
}

/** `bytes` is the text's UTF-8 size and `sizeLabel` how it reads ("12.3 KB"). */
export interface PromptFileDto {
  name: string;
  text: string;
  bytes: number;
  sizeLabel: string;
}

export const PROMPT_FILE_CHANGES = ['added', 'changed', 'removed'] as const;
export type PromptFileChange = (typeof PROMPT_FILE_CHANGES)[number];

export const PROMPT_FILE_NEEDS_YOU = ['bothChanged', 'youRemoved', 'builtInRemoved'] as const;
export type PromptFileNeedsYou = (typeof PROMPT_FILE_NEEDS_YOU)[number];

/** `added` and `removed` count lines. */
export interface PromptFileChangeDto {
  name: string;
  change: PromptFileChange;
  patch: string;
  added: number;
  removed: number;
}

export interface PromptFileUpdateDto extends PromptFileChangeDto {
  /** Null when it applies cleanly. */
  needsYou: PromptFileNeedsYou | null;
}

export const PROMPT_WARNING_KINDS = [
  'placeholderMissing',
  'placeholderUnknown',
  'unknownTag',
  'placeholderInFile',
  'updateWaiting',
] as const;
export type PromptWarningKind = (typeof PROMPT_WARNING_KINDS)[number];

export interface PromptWarningDto {
  kind: PromptWarningKind;
  message: string;
  placeholder: string | null;
  tag: string | null;
  line: number | null;
  file: string | null;
}

export interface PromptSavePreviewDto {
  key: PromptKey;
  inUseVersion: number | null;
  nextVersion: number;
  patch: string;
  bytes: number;
  warnings: PromptWarningDto[];
  fileChanges: PromptFileChangeDto[];
}

/** How many prompts wait on an admin for a built-in change; 0 for everyone else. */
export interface PromptMarkDto {
  count: number;
}

/** The built-in change a version has not taken in. */
export interface PromptWaitingDto {
  changedLabel: string;
  /** Empty when only files changed. */
  patch: string;
  /** Every built-in file that changed. */
  fileChanges: PromptFileChangeDto[];
}

/** The version in use, else the newest. */
export interface PromptCustomDto {
  number: number;
  text: string;
  inUse: boolean;
  by: string;
  atLabel: string;
  note: string;
  baseLabel: string;
  /** The built-in this version started from, for the editor's live diff. */
  baseText: string;
  files: PromptFileDto[];
  /** The files of the built-in this version started from. */
  baseFiles: PromptFileDto[];
  /** Set when this version is behind the current built-in and that change is not kept, in use or not. */
  waiting: PromptWaitingDto | null;
}

export interface PromptUpdateDto {
  changedLabel: string;
  baseLabel: string;
  patch: string;
  /** True only when the text and every file apply cleanly and there is no `mergedProblem`. */
  appliesCleanly: boolean;
  mergedText: string;
  /** Every file the built-in changed, and any other that needs you. */
  fileChanges: PromptFileUpdateDto[];
  mergedFiles: PromptFileDto[];
  textAppliesCleanly: boolean;
  /** Why the merged result can't be saved. */
  mergedProblem: string | null;
}

export interface PromptDto {
  key: PromptKey;
  file: string;
  name: string;
  whenRuns: string;
  servedBy: string;
  readBy: string;
  note: string | null;
  placeholders: string[];
  insertedParts: string[];
  status: PromptStatus;
  builtInText: string;
  builtInHash: string;
  custom: PromptCustomDto | null;
  yourChangesPatch: string | null;
  /** Only when the status is builtInUpdated. */
  update: PromptUpdateDto | null;
  /** AgentSections.Check errors in the text in use and its .md files; where there is one, agents get only untagged text. */
  sectionErrors: number;
  builtInFiles: PromptFileDto[];
  yourFileChanges: PromptFileChangeDto[];
  /** The names of the version in use and of the current built-in ("v4", "built-in@1a2b3c4d"). */
  inUseRef: string;
  builtInRef: string;
}

export interface PromptStageDto {
  id: PromptStage;
  name: string;
  when: string;
  prompts: PromptDto[];
}

export interface PromptAgentDto {
  id: string;
  label: string;
}

export interface PromptBuiltInOnlyDto {
  name: string;
  why: string;
}

/** The rules a save checks, served from the server's PromptTextRules so the editor keeps no copies (SHIP-2444). */
export interface PromptRulesDto {
  maxNoteLength: number;
  noteRequired: boolean;
  maxTextBytes: number;
  maxFiles: number;
  maxFileBytes: number;
  maxFileNameLength: number;
}

export interface PromptsPageDto {
  stages: PromptStageDto[];
  customCount: number;
  canEdit: boolean;
  adminNames: string[];
  agents: PromptAgentDto[];
  builtInOnly: PromptBuiltInOnlyDto[];
  rules: PromptRulesDto;
}

export interface PromptVersionDto {
  number: number;
  note: string;
  by: string;
  atLabel: string;
  inUse: boolean;
  source: PromptVersionSource;
  text: string;
  /** The agent that saved the version over MCP ("Claude Code (claude.ai)"); null for a web save. */
  agent: string | null;
  files: PromptFileDto[];
  /** "stage.py added, scenes.md added, 2 more", or "no files". */
  filesLabel: string;
}

/** Newest first. */
export interface PromptHistoryDto {
  key: PromptKey;
  versions: PromptVersionDto[];
  baseLabel: string | null;
}

export interface PromptLayerDto {
  kind: PromptLayerKind;
  title: string;
  text: string | null;
  planned: boolean;
  note: string | null;
}

/** `text` is the prompt exactly as that agent gets it, placeholders unfilled. */
export interface PromptAssembledDto {
  key: PromptKey;
  agent: string;
  layers: PromptLayerDto[];
  text: string;
}

export interface PromptSaveDto {
  text: string;
  note: string;
  source: PromptVersionSource;
  /** Null or left out keeps the files of the version in use. */
  files?: PromptFile[] | null;
  /** The `inUseRef` the page showed. */
  basedOn?: string | null;
  /** The `builtInRef` an update was reviewed against. */
  builtIn?: string | null;
  /** The `builtInRef` ticked as taken in; null or left out when unticked. */
  tookInBuiltIn?: string | null;
  /** The version the text started from while the built-in is in use. */
  fromVersion?: number | null;
}

export interface PromptSavedDto {
  key: PromptKey;
  status: PromptStatus;
  inUseVersion: number | null;
}

const promptsPath = (projectId: string) => `/api/projects/${encodeURIComponent(projectId)}/prompts`;
const promptPath = (projectId: string, key: PromptKey) =>
  `${promptsPath(projectId)}/${encodeURIComponent(key)}`;

/** GET api/projects/{id}/prompts: every prompt, grouped by stage. */
export function getPrompts(projectId: string): Promise<PromptsPageDto> {
  return api.get<PromptsPageDto>(promptsPath(projectId));
}

/** GET …/prompts/mark: the count for the menu's dot. */
export function getPromptMark(projectId: string): Promise<PromptMarkDto> {
  return api.get<PromptMarkDto>(`${promptsPath(projectId)}/mark`);
}

/** GET …/prompts/{prompt}/history: every version, newest first. */
export function getPromptHistory(projectId: string, key: PromptKey): Promise<PromptHistoryDto> {
  return api.get<PromptHistoryDto>(`${promptPath(projectId, key)}/history`);
}

/** GET …/prompts/{prompt}/assembled?agent=: the layers and text that agent gets. */
export function getPromptAssembled(
  projectId: string,
  key: PromptKey,
  agent: string,
): Promise<PromptAssembledDto> {
  return api.get<PromptAssembledDto>(
    `${promptPath(projectId, key)}/assembled?agent=${encodeURIComponent(agent)}`,
  );
}

/** POST …/prompts/{prompt}/versions: saves a new custom version and puts it in use (admin). */
export function savePromptVersion(
  projectId: string,
  key: PromptKey,
  body: PromptSaveDto,
): Promise<PromptSavedDto> {
  return api.post<PromptSavedDto>(`${promptPath(projectId, key)}/versions`, body);
}

/** POST …/prompts/{prompt}/use-built-in: agents get the built-in again; versions are kept (admin). */
export function usePromptBuiltIn(projectId: string, key: PromptKey): Promise<PromptSavedDto> {
  return api.post<PromptSavedDto>(`${promptPath(projectId, key)}/use-built-in`);
}

/** POST …/prompts/{prompt}/versions/{number}/use: puts that version back in use (admin). */
export function usePromptVersion(
  projectId: string,
  key: PromptKey,
  number: number,
): Promise<PromptSavedDto> {
  return api.post<PromptSavedDto>(
    `${promptPath(projectId, key)}/versions/${encodeURIComponent(String(number))}/use`,
  );
}

/** POST …/prompts/{prompt}/update/keep: keeps the custom version as it is until the built-in changes again (admin). */
export function keepPromptMine(projectId: string, key: PromptKey): Promise<PromptSavedDto> {
  return api.post<PromptSavedDto>(`${promptPath(projectId, key)}/update/keep`);
}

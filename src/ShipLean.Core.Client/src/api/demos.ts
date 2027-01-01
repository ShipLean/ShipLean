// The sprint demo, its project settings, brand and YouTube wire shapes, and every demo route. C#: ShipLean.Contracts.Demos.
// Round-tripped by demos.test.ts over TestSupport/DtoFixtures/demos. Labels are made by the server; the client formats nothing.
import { api, sendForm } from './client';
import { sendFormWithProgress, type UploadOptions } from './upload';
import type { AgentStartBlock } from './agentSessions';
import type { StateRef, WorkItemTypeId } from './refs';

export const SPRINT_DEMO_STATUSES = [
  'none',
  'closable',
  'requested',
  'working',
  'ready',
  'failed',
  'blocked',
] as const;
export type SprintDemoStatus = (typeof SPRINT_DEMO_STATUSES)[number];

export const YOU_TUBE_DEMO_STATES = ['none', 'pending', 'published', 'failed', 'deleted'] as const;
export type YouTubeDemoState = (typeof YOU_TUBE_DEMO_STATES)[number];

export const YOU_TUBE_VISIBILITIES = ['public', 'unlisted', 'private'] as const;
export type YouTubeVisibility = (typeof YOU_TUBE_VISIBILITIES)[number];

export const YOU_TUBE_CONNECTION_STATUSES = [
  'off',
  'notConnected',
  'pending',
  'connected',
] as const;
export type YouTubeConnectionStatus = (typeof YOU_TUBE_CONNECTION_STATUSES)[number];

/** Null until the sprint has a BAU item. */
export interface SprintDemoRunDto {
  itemKey: string;
  itemUrl: string;
  sessionState: string | null;
  requestedLabel: string;
  uploadExpiresLabel: string | null;
  itemTitle: string;
  itemType: WorkItemTypeId;
  /** The requested label with who asked ("Requested today at 10:15 by Joel Dickson"); null when nobody is recorded. */
  requestedByLabel: string | null;
}

/** The sprint's three numbers: committed and completed points, and the Features its stories and bugs belong to. */
export interface SprintDemoNumbersDto {
  committed: number;
  completed: number;
  featuresMoved: number;
}

/** A Failed demo whose agent session ended with words: ShipLean's sentence without the quote, and the agent's words. */
export interface SprintDemoAgentSaidDto {
  message: string;
  text: string;
}

export interface SprintDemoVideoDto {
  attachmentId: string;
  /** `/api/attachments/{id}/content`. */
  contentUrl: string;
  name: string;
  sizeBytes: number;
  durationSeconds: number;
  durationLabel: string;
  deliveredLabel: string;
  /** The thumbnail that came with the video; null when none did. */
  posterUrl: string | null;
}

export interface SprintDemoChapterDto {
  title: string;
  startSeconds: number;
  startLabel: string;
  featureKey: string | null;
}

export interface SprintDemoFeatureDto {
  key: string;
  title: string;
  state: StateRef;
  url: string;
}

export interface SprintDemoYouTubeDto {
  state: YouTubeDemoState;
  watchUrl: string | null;
  embedUrl: string | null;
  privacy: YouTubeVisibility | null;
  failureMessage: string | null;
  /** When the video was deleted from YouTube and by whom; set only when the state is `deleted`. */
  deletedLabel: string | null;
  /** What YouTube did not take for a video that is up, such as its thumbnail; null otherwise. */
  warning: string | null;
}

/** Something a person should know about a delivered demo: a sentence, and the lines under it. */
export interface DemoNoticeDto {
  text: string;
  lines: string[];
}

export interface SprintDemoActionsDto {
  canCreate: boolean;
  createBlockedMessage: string | null;
  /** A sentence for a person when the connection's newest delivery failed; null otherwise. */
  createWarning: string | null;
  canRetryYouTube: boolean;
}

export interface SprintDemoDto {
  sprintId: string;
  sprintName: string;
  status: SprintDemoStatus;
  statusMessage: string | null;
  run: SprintDemoRunDto | null;
  /** Set whenever a video exists, in any status. */
  video: SprintDemoVideoDto | null;
  chapters: SprintDemoChapterDto[];
  features: SprintDemoFeatureDto[];
  scriptHtml: string | null;
  youTube: SprintDemoYouTubeDto;
  actions: SprintDemoActionsDto;
  numbers: SprintDemoNumbersDto;
  /** Set only when the status message quotes what the agent said; `statusMessage` still carries the whole sentence. */
  agentSaid: SprintDemoAgentSaidDto | null;
  /** The sentence to show on a Ready demo that could not read the project's analytics; null otherwise. */
  analyticsWarning: string | null;
  /** Empty when there is nothing to say. */
  notices: DemoNoticeDto[];
}

export interface DemoAgentCheckDto {
  ready: boolean;
  block: AgentStartBlock | null;
  message: string;
}

export interface DemoDefaultTokenDto {
  name: string;
  value: string;
}

export interface ProjectDemoBrandDto {
  /** Null means ShipLean's logo. */
  logoUrl: string | null;
  logoContentType: string | null;
  tokens: string;
  defaultTokens: DemoDefaultTokenDto[];
}

export interface YouTubeProjectDto {
  status: YouTubeConnectionStatus;
  channelTitle: string | null;
  visibility: YouTubeVisibility | null;
  checkedLabel: string | null;
  refusal: string | null;
}

export const DEMO_ASSET_KINDS = [
  'music',
  'voice',
  'logo',
  'image',
  'font',
  'clip',
  'other',
] as const;
export type DemoAssetKind = (typeof DEMO_ASSET_KINDS)[number];

/** What a browser can do with the stored type. */
export const DEMO_ASSET_PREVIEWS = ['audio', 'video', 'image', 'none'] as const;
export type DemoAssetPreview = (typeof DEMO_ASSET_PREVIEWS)[number];

/** One demo asset: a file with a name, a kind, a note on when to use it and a source. */
export interface DemoAssetDto {
  id: string;
  name: string;
  kind: DemoAssetKind;
  whenToUse: string | null;
  source: string | null;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  /** About the current file, made by the server ("added Fri 11 Dec 2026 by Priya Shah"). */
  addedLabel: string;
  preview: DemoAssetPreview;
  /** `/api/projects/{id}/demo-assets/{assetId}/content?v={fileId}`. */
  contentUrl: string;
}

/** Ordered by kind as DEMO_ASSET_KINDS lists them, then by name. */
export interface DemoAssetsDto {
  maxBytes: number;
  assets: DemoAssetDto[];
}

/** What the Add and Edit dialogs send. `file` is the last part of the form; without it an edit keeps the file. */
export interface DemoAssetForm {
  name: string;
  kind: DemoAssetKind;
  whenToUse: string;
  source: string;
  file?: File;
}

export type { UploadOptions };

export interface ProjectDemoSettingsDto {
  automatic: boolean;
  environment: string;
  agentCheck: DemoAgentCheckDto;
  brand: ProjectDemoBrandDto;
  youTube: YouTubeProjectDto;
  assets: DemoAssetsDto;
}

export interface ProjectDemoSettingsPut {
  automatic: boolean;
  environment: string | null;
}

export interface DemoTokensPut {
  tokens: string | null;
}

export interface YouTubeStartDto {
  url: string;
}

export interface YouTubeCheckRequest {
  visibility: YouTubeVisibility;
}

export interface YouTubeDisconnectDto {
  revoked: boolean;
  message: string | null;
}

/** The answer to the agent's upload (`POST /api/uploads/demo`). */
export interface DemoUploadedDto {
  /** Set for a sprint's demo. */
  sprintName: string | null;
  /** Sent only for a Feature's demo, with its title. */
  featureKey?: string;
  featureTitle?: string;
  videoAttachmentId: string;
  videoBytes: number;
  chapters: number;
  openUrl: string;
}

export interface DemoChapterJson {
  title: string;
  startSeconds: number;
  featureKey: string | null;
}

/**
 * What the video shows of one Feature. `screens` counts its new or changed screens, `clips` the ones a recording shows working, and `pictures` the ones
 * shown in a still picture. A file stored before `screens` and `pictures` existed has neither.
 */
export interface DemoFeatureScreensJson {
  key: string;
  screensChanged: boolean | null;
  screens?: number | null;
  clips: number | null;
  pictures?: number | null;
  noClipsReason: string | null;
}

/** The `sprint-demo-chapters.json` shape. */
export interface DemoChaptersJson {
  durationSeconds: number;
  chapters: DemoChapterJson[];
  /** Whether the agent could read the project's analytics; absent or null when it did not say. */
  analytics?: 'read' | 'unreachable' | 'notSetUp' | null;
  /** One entry for each Feature the video has a chapter about; absent or null in a file stored before uploads carried it. */
  features?: DemoFeatureScreensJson[] | null;
}

/** What the prompt and `create_sprint_demo` carry (server side only; pinned here by its fixtures). */
export interface DemoBrand {
  logoIsDefault: boolean;
  logoSvg: string | null;
  logoUrl: string | null;
  logoContentType: string | null;
  logoUrlExpiresAt: string | null;
  tokensAreDefault: boolean;
  tokensCss: string;
  logoFallbackReason: string | null;
}

export const fetchSprintDemo = (sprintId: string) =>
  api.get<SprintDemoDto>(`/api/sprints/${sprintId}/demo`);
export const createSprintDemo = (sprintId: string) =>
  api.post<SprintDemoDto>(`/api/sprints/${sprintId}/demo`);
export const retryYouTube = (sprintId: string) =>
  api.post<SprintDemoDto>(`/api/sprints/${sprintId}/demo/youtube/retry`);

export const fetchDemoSettings = (projectId: string) =>
  api.get<ProjectDemoSettingsDto>(`/api/projects/${projectId}/demo-settings`);
export const saveDemoSettings = (projectId: string, put: ProjectDemoSettingsPut) =>
  api.put<ProjectDemoSettingsDto>(`/api/projects/${projectId}/demo-settings`, put);

export function uploadDemoLogo(projectId: string, file: File): Promise<ProjectDemoBrandDto> {
  const form = new FormData();
  form.append('file', file, file.name);
  return sendForm<ProjectDemoBrandDto>(
    'PUT',
    `/api/projects/${projectId}/demo-brand/logo`,
    form,
    'That logo is over 1 MB. Pick a smaller one',
  );
}
export const removeDemoLogo = (projectId: string) =>
  api.delete<ProjectDemoBrandDto>(`/api/projects/${projectId}/demo-brand/logo`);
export const saveDemoTokens = (projectId: string, put: DemoTokensPut) =>
  api.put<ProjectDemoBrandDto>(`/api/projects/${projectId}/demo-brand/tokens`, put);

export const startYouTube = (projectId: string) =>
  api.post<YouTubeStartDto>(`/api/projects/${projectId}/youtube/start`);
export const checkYouTube = (projectId: string, request: YouTubeCheckRequest) =>
  api.post<YouTubeProjectDto>(`/api/projects/${projectId}/youtube/check`, request);
export const disconnectYouTube = (projectId: string) =>
  api.post<YouTubeDisconnectDto>(`/api/projects/${projectId}/youtube/disconnect`);

const assetsPath = (projectId: string) => `/api/projects/${projectId}/demo-assets`;

// The parts go in the order the server reads them: the fields first, the file last.
function assetForm(form: DemoAssetForm): FormData {
  const data = new FormData();
  data.append('name', form.name);
  data.append('kind', form.kind);
  data.append('whenToUse', form.whenToUse);
  data.append('source', form.source);
  if (form.file !== undefined) data.append('file', form.file, form.file.name);
  return data;
}

const ASSET_TOO_LARGE = 'That file is too large to upload. Pick a smaller one';

export const addDemoAsset = (projectId: string, form: DemoAssetForm, options?: UploadOptions) =>
  sendFormWithProgress<DemoAssetsDto>(
    'POST',
    assetsPath(projectId),
    assetForm(form),
    ASSET_TOO_LARGE,
    options,
  );
export const editDemoAsset = (
  projectId: string,
  assetId: string,
  form: DemoAssetForm,
  options?: UploadOptions,
) =>
  sendFormWithProgress<DemoAssetsDto>(
    'PUT',
    `${assetsPath(projectId)}/${assetId}`,
    assetForm(form),
    ASSET_TOO_LARGE,
    options,
  );
export const removeDemoAsset = (projectId: string, assetId: string) =>
  api.delete<DemoAssetsDto>(`${assetsPath(projectId)}/${assetId}`);
export const restoreDemoAsset = (projectId: string, assetId: string) =>
  api.post<DemoAssetsDto>(`${assetsPath(projectId)}/${assetId}/restore`);

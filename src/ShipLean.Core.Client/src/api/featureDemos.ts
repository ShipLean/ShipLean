// A finished Feature's demo and its routes. C#: ShipLean.Contracts.Demos.
// Round-tripped by featureDemos.test.ts over TestSupport/DtoFixtures/demos. Labels are made by the server; the client formats nothing.
import { api } from './client';
import type {
  DemoNoticeDto,
  SprintDemoAgentSaidDto,
  SprintDemoChapterDto,
  SprintDemoRunDto,
  SprintDemoVideoDto,
  SprintDemoYouTubeDto,
} from './demos';
import type { StateRef, WorkItemTypeId } from './refs';

export const FEATURE_DEMO_STATUSES = [
  'notFinished',
  'none',
  'requested',
  'blocked',
  'working',
  'ready',
  'failed',
] as const;

export type FeatureDemoStatus = (typeof FEATURE_DEMO_STATUSES)[number];

/** A link to a Feature's demo page, with the video's length. */
export interface FeatureDemoLinkDto {
  pageUrl: string;
  durationLabel: string;
}

export interface FeatureDemoBandDto {
  headline: string;
  detail: string | null;
}

export interface FeatureDemoActionsDto {
  canCreate: boolean;
  /** The button's words. */
  createLabel: string;
  createBlockedMessage: string | null;
  createWarning: string | null;
  canRetryYouTube: boolean;
}

/**
 * One story or bug the demo covers; `featureKey` is the demo's Feature or one under it. Each Feature under the demo's own is
 * listed too, before its items, with its own key as `featureKey`. `closed` and `total` count only stories and bugs.
 */
export interface FeatureDemoCoveredDto {
  key: string;
  title: string;
  type: WorkItemTypeId;
  state: StateRef;
  url: string;
  featureKey: string;
}

export interface FeatureDemoDto {
  featureKey: string;
  featureTitle: string;
  state: StateRef;
  /** False only when sprints are on and there is no video. */
  show: boolean;
  status: FeatureDemoStatus;
  band: FeatureDemoBandDto;
  run: SprintDemoRunDto | null;
  /** Set whenever a video exists, in any status. */
  video: SprintDemoVideoDto | null;
  chapters: SprintDemoChapterDto[];
  scriptHtml: string | null;
  youTube: SprintDemoYouTubeDto;
  actions: FeatureDemoActionsDto;
  agentSaid: SprintDemoAgentSaidDto | null;
  analyticsWarning: string | null;
  /** Null while the Feature isn't finished. */
  finishedLabel: string | null;
  /** Null when nobody started work. */
  builtInLabel: string | null;
  closed: number;
  total: number;
  fromBeforeReopen: boolean;
  covered: FeatureDemoCoveredDto[];
  /** Empty when there is nothing to say. */
  notices: DemoNoticeDto[];
}

const demoPath = (projectId: string, itemKey: string) =>
  `/api/projects/${encodeURIComponent(projectId)}/work-items/by-key/${encodeURIComponent(itemKey)}/demo`;

export const fetchFeatureDemo = (projectId: string, itemKey: string) =>
  api.get<FeatureDemoDto>(demoPath(projectId, itemKey));
export const createFeatureDemo = (projectId: string, itemKey: string) =>
  api.post<FeatureDemoDto>(demoPath(projectId, itemKey));
export const retryFeatureDemoYouTube = (projectId: string, itemKey: string) =>
  api.post<FeatureDemoDto>(`${demoPath(projectId, itemKey)}/youtube/retry`);

import type { FeatureDemoLinkDto } from './featureDemos';
import { api } from './client';
import type { AttachmentDto } from './attachments';
import type { DesignVersionDto } from './designReview';
import type { StateRef } from './refs';

/** How a Feature's mock-ups are labelled on Design › Mock-ups (C#: MockupLabel). */
export type MockupLabel = 'proposed' | 'inProgress' | 'shipped' | 'dropped';

/** A marked picture. `url` is `/api/attachments/{id}/content`. */
export interface MockupPictureDto {
  id: string;
  name: string;
  url: string;
}

/** One screen: a light picture and its dark partner when there is one. `name` is the light file's name. */
export interface MockupScreenDto {
  name: string;
  light: MockupPictureDto;
  dark: MockupPictureDto | null;
}

/** A marked HTML page: a screen mock-up, a design, or both. `openComments` counts a design's open comments. */
export interface MockupPageDto {
  id: string;
  name: string;
  sizeBytes: number;
  design: boolean;
  openComments: number;
  /** The screen mock-up mark (a page can be both a screen mock-up and a design); the server always sends it. */
  screenMockup: boolean;
  /** A design's version as the review page shows it; null for a page that is not a design. */
  version: DesignVersionDto | null;
  /** The design's asks still to answer; 0 for a page that is not a design. */
  toAnswer: number;
}

/** One design on a Feature's row of Design › Mock-ups. */
export interface DesignMockupLinkDto {
  id: string;
  name: string;
  openComments: number;
  toAnswer: number;
}

/** One row of Design › Mock-ups. `screens` holds the first 8. */
export interface DesignMockupFeatureDto {
  id: string;
  key: string;
  title: string;
  state: StateRef;
  label: MockupLabel;
  screenCount: number;
  pageCount: number;
  lastAddedLabel: string;
  screens: MockupScreenDto[];
  /** How many of its pages are designs. */
  designCount: number;
  /** Its designs, one chip each; null when design review is off. */
  designs: DesignMockupLinkDto[] | null;
  /** The Feature's demo; null when it has no video. */
  demo: FeatureDemoLinkDto | null;
}

export interface DesignMockupCountsDto {
  all: number;
  proposed: number;
  inProgress: number;
  shipped: number;
  dropped: number;
}

export interface DesignMockupsDto {
  features: DesignMockupFeatureDto[];
  counts: DesignMockupCountsDto;
}

/** One Feature's marked files. `lastAddedLabel` is null when it has none. */
export interface FeatureMockupsDto {
  id: string;
  key: string;
  title: string;
  state: StateRef;
  label: MockupLabel;
  pages: MockupPageDto[];
  screens: MockupScreenDto[];
  lastAddedLabel: string | null;
  /** The Feature's demo; null when it has no video. */
  demo: FeatureDemoLinkDto | null;
}

/** Where a Feature's HTML mock-ups are served from: `/api/mockups/<token>/` (relative, trailing slash). */
export interface MockupFrameDto {
  baseUrl: string;
}

/** The body of POST /api/attachments/{id}/screen-mockup. */
export interface ScreenMockupRequest {
  screenMockup: boolean;
}

const designPath = (projectId: string) =>
  `/api/projects/${encodeURIComponent(projectId)}/design/mockups`;

export const fetchDesignMockups = (projectId: string) =>
  api.get<DesignMockupsDto>(designPath(projectId));

export const fetchFeatureMockups = (projectId: string, itemKey: string) =>
  api.get<FeatureMockupsDto>(`${designPath(projectId)}/${encodeURIComponent(itemKey)}`);

export const createMockupFrame = (projectId: string, itemKey: string) =>
  api.post<MockupFrameDto>(`${designPath(projectId)}/${encodeURIComponent(itemKey)}/frame`);

export const setScreenMockup = (attachmentId: string, screenMockup: boolean) =>
  api.post<AttachmentDto>(`/api/attachments/${encodeURIComponent(attachmentId)}/screen-mockup`, {
    screenMockup,
  } satisfies ScreenMockupRequest);

/** C#: DesignSystemStatus. */
export type DesignSystemStatus =
  'noRepository' | 'notRead' | 'unreadable' | 'noManifest' | 'broken' | 'ok' | 'stale';

/** C#: DesignCheckState. */
export type DesignCheckState = 'pass' | 'fail' | 'claimed' | 'notReported';

/** Where a reading came from. `sha` is 8 characters; the labels are dates in the viewer's zone. */
export interface DesignSourceDto {
  repo: string;
  repoUrl: string;
  branch: string;
  manifestPath: string;
  manifestUrl: string;
  sha: string | null;
  commitUrl: string | null;
  committedLabel: string | null;
  readLabel: string | null;
}

/** Why the newest commit gave no reading. */
export interface DesignProblemDto {
  message: string;
  sha: string;
  fileUrl: string;
}

export interface DesignCheckDto {
  id: string;
  name: string;
  state: DesignCheckState;
  found: string;
  fixPrompt: string | null;
  storyKey: string | null;
}

export interface DesignTierDto {
  id: string;
  name: string;
  what: string;
  passed: number;
  checks: DesignCheckDto[];
}

/** `isBackground`: drawn as a plain swatch. Contrast is the lowest over the surfaces it is checked on. */
export interface DesignRoleDto {
  role: string;
  description: string;
  optional: boolean;
  token: string;
  light: string | null;
  dark: string | null;
  isBackground: boolean;
  onLight: string | null;
  onDark: string | null;
  contrastLight: number | null;
  contrastDark: number | null;
  needs: number | null;
  passes: boolean | null;
}

export interface DesignScaleTokenDto {
  token: string;
  value: string | null;
  px: number | null;
}

export interface DesignScalesDto {
  type: DesignScaleTokenDto[];
  space: DesignScaleTokenDto[];
  radius: DesignScaleTokenDto[];
  shadow: DesignScaleTokenDto[];
}

/** `dataUri` is `data:image/svg+xml;base64,…`; null when the file is missing or too large. */
export interface DesignLogoDto {
  key: string;
  path: string;
  dataUri: string | null;
}

export interface DesignAgentFileDto {
  label: string;
  path: string;
}

export interface DesignSystemDetailDto {
  name: string;
  look: string | null;
  tier: number;
  tierLabel: string;
  headline: string;
  tiers: DesignTierDto[];
  roles: DesignRoleDto[];
  scales: DesignScalesDto;
  fontBody: string | null;
  fontMono: string | null;
  logos: DesignLogoDto[];
  tokensCss: string;
  agentFiles: DesignAgentFileDto[];
  tryPrompt: string;
}

/** `system` is set for `ok` and `stale`; `setupPrompt` for `noManifest` and `broken`. */
export interface DesignSystemDto {
  status: DesignSystemStatus;
  source: DesignSourceDto | null;
  problem: DesignProblemDto | null;
  setupPrompt: string | null;
  system: DesignSystemDetailDto | null;
}

export interface DesignCheckStoryDto {
  key: string;
}

const systemPath = (projectId: string) =>
  `/api/projects/${encodeURIComponent(projectId)}/design/system`;

export const fetchDesignSystem = (projectId: string) =>
  api.get<DesignSystemDto>(systemPath(projectId));

export const readDesignSystem = (projectId: string) =>
  api.post<DesignSystemDto>(`${systemPath(projectId)}/read`);

export const addDesignCheckStory = (projectId: string, checkId: string) =>
  api.post<DesignCheckStoryDto>(
    `${systemPath(projectId)}/checks/${encodeURIComponent(checkId)}/story`,
  );

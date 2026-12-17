import { api } from './client';
import type { AttachmentDto } from './attachments';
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

/** A marked HTML page. */
export interface MockupPageDto {
  id: string;
  name: string;
  sizeBytes: number;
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

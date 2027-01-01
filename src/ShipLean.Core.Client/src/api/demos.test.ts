import { afterEach, expect, test, vi } from 'vitest';
import none from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-none.json';
import working from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-working.json';
import ready from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready.json';
import unreachable from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready-analytics-unreachable.json';
import notices from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready-notices.json';
import unlisted from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-unlisted.json';
import priv from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-private.json';
import failed from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-failed.json';
import deleted from '../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-deleted.json';
import settings from '../../../ShipLean.TestSupport/DtoFixtures/demos/project-demo-settings.json';
import branded from '../../../ShipLean.TestSupport/DtoFixtures/demos/project-demo-settings-branded.json';
import brand from '../../../ShipLean.TestSupport/DtoFixtures/demos/demo-brand.json';
import brandDefault from '../../../ShipLean.TestSupport/DtoFixtures/demos/demo-brand-default.json';
import brandFallback from '../../../ShipLean.TestSupport/DtoFixtures/demos/demo-brand-logo-fallback.json';
import chapters from '../../../ShipLean.TestSupport/DtoFixtures/demos/demo-chapters.json';
import assets from '../../../ShipLean.TestSupport/DtoFixtures/demos/demo-assets.json';
import disconnect from '../../../ShipLean.TestSupport/DtoFixtures/demos/youtube-disconnect.json';
import {
  addDemoAsset,
  DEMO_ASSET_KINDS,
  DEMO_ASSET_PREVIEWS,
  editDemoAsset,
  removeDemoAsset,
  restoreDemoAsset,
  SPRINT_DEMO_STATUSES,
  YOU_TUBE_DEMO_STATES,
  YOU_TUBE_VISIBILITIES,
  YOU_TUBE_CONNECTION_STATUSES,
  type DemoBrand,
  type DemoAssetsDto,
  type DemoChaptersJson,
  type DemoUploadedDto,
  type ProjectDemoSettingsDto,
  type SprintDemoDto,
  type YouTubeDisconnectDto,
} from './demos';

// Typecheck fails if the fixture lacks a field, has one of the wrong type, or has one the type doesn't declare.
type DeepWiden<T> = T extends string
  ? string
  : T extends number
    ? number
    : T extends boolean
      ? boolean
      : T extends readonly (infer U)[]
        ? DeepWiden<U>[]
        : T extends object
          ? { [K in keyof T]: DeepWiden<T[K]> }
          : T;

type NoExtraKeys<U, T> = U extends readonly (infer UE)[]
  ? T extends readonly (infer TE)[]
    ? NoExtraKeys<UE, TE>[]
    : U
  : U extends object
    ? T extends object
      ? { [K in keyof U]: K extends keyof T ? NoExtraKeys<U[K], T[K]> : never }
      : U
    : U;

function typed<T>() {
  return <U extends DeepWiden<T>>(value: U & NoExtraKeys<U, DeepWiden<T>>): DeepWiden<T> => value;
}

test('demoFixtures_ShouldTypeEverySprintDemo', () => {
  const demos = [
    typed<SprintDemoDto>()(none),
    typed<SprintDemoDto>()(working),
    typed<SprintDemoDto>()(ready),
    typed<SprintDemoDto>()(unreachable),
    typed<SprintDemoDto>()(notices),
    typed<SprintDemoDto>()(unlisted),
    typed<SprintDemoDto>()(priv),
    typed<SprintDemoDto>()(failed),
  ];
  for (const demo of demos) {
    expect(SPRINT_DEMO_STATUSES).toContain(demo.status);
    expect(YOU_TUBE_DEMO_STATES).toContain(demo.youTube.state);
  }
  expect(ready.video.contentUrl).toBe(`/api/attachments/${ready.video.attachmentId}/content`);
  expect(ready.analyticsWarning).toBeNull();
  expect(unreachable.analyticsWarning).toBe(
    "This demo could not read the project's analytics, so it shows no measure results. Remake it once the analytics can be reached.",
  );
  expect(priv.youTube.privacy).toBe('private');
  expect(YOU_TUBE_VISIBILITIES).toContain(unlisted.youTube.privacy);
  expect(failed.youTube.state).toBe('failed');
});

test('demoFixtures_ShouldTypeADeletedYouTubeVideo', () => {
  const demo = typed<SprintDemoDto>()(deleted);

  expect(YOU_TUBE_DEMO_STATES).toContain(demo.youTube.state);
  expect(demo.youTube).toEqual({
    state: 'deleted',
    watchUrl: null,
    embedUrl: null,
    privacy: null,
    failureMessage: null,
    deletedLabel: '29 Dec at 13:05 by Alexandria Montgomery-Fitzgerald',
    warning: null,
  });
});

test('demoFixtures_ShouldTypeSettingsBrandAndTheRest', () => {
  for (const file of [settings, branded]) {
    const typedSettings = typed<ProjectDemoSettingsDto>()(file);
    expect(YOU_TUBE_CONNECTION_STATUSES).toContain(typedSettings.youTube.status);
    expect(typedSettings.brand.defaultTokens).toHaveLength(7);
  }
  expect(branded.brand.logoUrl).not.toBeNull();
  for (const file of [brand, brandDefault, brandFallback]) typed<DemoBrand>()(file);
  expect(brandDefault.logoIsDefault).toBe(true);
  expect(brandFallback.logoFallbackReason).not.toBeNull();
  typed<DemoChaptersJson>()(chapters);
  typed<YouTubeDisconnectDto>()(disconnect);
});

// No pinned file for the upload answer: the literal is the K4 record's fields, typed the same way.
test('demoUploaded_ShouldTypeTheUploadAnswer', () => {
  const uploaded = typed<DemoUploadedDto>()({
    sprintName: 'Sprint 24',
    videoAttachmentId: ready.video.attachmentId,
    videoBytes: ready.video.sizeBytes,
    chapters: ready.chapters.length,
    openUrl: '/p/SHIP/items/SHIP-200',
  });
  expect(uploaded.chapters).toBe(2);
});

test('demoAssetsFixture_ShouldTypeEveryAssetAndCoverEveryKindButOther', () => {
  const typedAssets = typed<DemoAssetsDto>()(assets);
  const kinds = new Set(typedAssets.assets.map((asset) => asset.kind));

  expect(typedAssets.assets).toHaveLength(8);
  expect([...DEMO_ASSET_KINDS].filter((kind) => !kinds.has(kind))).toEqual(['other']);
  for (const asset of typedAssets.assets) expect(DEMO_ASSET_PREVIEWS).toContain(asset.preview);
  expect(settings.assets).toEqual({ maxBytes: assets.maxBytes, assets: [] });
  expect(typed<DemoAssetsDto>()(branded.assets)).toBeDefined();
});

// The browser's XMLHttpRequest, as far as an upload uses it: it keeps what was sent and answers at once.
class AnsweringXhr {
  static sent: { method: string; url: string; body: FormData }[] = [];
  status = 200;
  responseText = JSON.stringify(assets);
  withCredentials = false;
  upload = { onprogress: null };
  onload: (() => void) | null = null;
  onerror: (() => void) | null = null;
  onabort: (() => void) | null = null;
  private call = { method: '', url: '' };
  open(method: string, url: string) {
    this.call = { method, url };
  }
  setRequestHeader() {}
  send(body: FormData) {
    AnsweringXhr.sent.push({ ...this.call, body });
    this.onload?.();
  }
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  AnsweringXhr.sent = [];
});

const partNames = (body: FormData) => {
  const names: string[] = [];
  body.forEach((_value, name) => names.push(name));
  return names;
};

const file = () => new File(['abc'], 'bed.mp3', { type: 'audio/mpeg' });
const form = { name: 'Bed', kind: 'music', whenToUse: 'Under a voice.', source: '' } as const;

test('addDemoAsset_ShouldSendTheFieldsInOrderWithTheFileLast', async () => {
  vi.stubGlobal('XMLHttpRequest', AnsweringXhr);

  const answer = await addDemoAsset('p1', { ...form, file: file() });

  const sent = AnsweringXhr.sent[0];
  expect(sent).toMatchObject({ method: 'POST', url: '/api/projects/p1/demo-assets' });
  expect(partNames(sent.body)).toEqual(['name', 'kind', 'whenToUse', 'source', 'file']);
  expect(sent.body.get('kind')).toBe('music');
  expect((sent.body.get('file') as File).name).toBe('bed.mp3');
  expect(answer.assets).toHaveLength(8);
});

test('editDemoAsset_WithoutAFile_ShouldSendNoFilePart', async () => {
  vi.stubGlobal('XMLHttpRequest', AnsweringXhr);

  await editDemoAsset('p1', 'a1', form);

  const sent = AnsweringXhr.sent[0];
  expect(sent).toMatchObject({ method: 'PUT', url: '/api/projects/p1/demo-assets/a1' });
  expect(partNames(sent.body)).toEqual(['name', 'kind', 'whenToUse', 'source']);
});

test('editDemoAsset_WithAFile_ShouldSendItLast', async () => {
  vi.stubGlobal('XMLHttpRequest', AnsweringXhr);

  await editDemoAsset('p1', 'a1', { ...form, file: file() });

  expect(partNames(AnsweringXhr.sent[0].body).at(-1)).toBe('file');
});

test('removeAndRestoreDemoAsset_ShouldCallTheirRoutes', async () => {
  const fetchStub = vi.fn(async () => new Response(JSON.stringify(assets), { status: 200 }));
  vi.stubGlobal('fetch', fetchStub);

  await removeDemoAsset('p1', 'a1');
  await restoreDemoAsset('p1', 'a1');

  const calls = fetchStub.mock.calls as unknown as [string, RequestInit][];
  expect(calls.map(([url, init]) => `${init.method} ${url}`)).toEqual([
    'DELETE /api/projects/p1/demo-assets/a1',
    'POST /api/projects/p1/demo-assets/a1/restore',
  ]);
});

import { afterEach, describe, expect, test, vi } from 'vitest';
import attachments from '../../../ShipLean.TestSupport/DtoFixtures/attachments/attachments.json';
import designMockups from '../../../ShipLean.TestSupport/DtoFixtures/design/design-mockups.json';
import featureMockups from '../../../ShipLean.TestSupport/DtoFixtures/design/feature-mockups.json';
import frame from '../../../ShipLean.TestSupport/DtoFixtures/design/mockup-frame.json';
import request from '../../../ShipLean.TestSupport/DtoFixtures/design/screen-mockup-request.json';
import labels from '../../../ShipLean.TestSupport/DtoFixtures/design/mockup-labels.json';
import { apiErrorCodes } from './client';
import {
  addDesignCheckStory,
  createMockupFrame,
  fetchDesignMockups,
  fetchDesignSystem,
  fetchFeatureMockups,
  readDesignSystem,
  setScreenMockup,
  type DesignSystemDto,
  type DesignSystemStatus,
  type DesignCheckState,
  type DesignMockupsDto,
  type FeatureMockupsDto,
  type MockupFrameDto,
  type MockupLabel,
  type ScreenMockupRequest,
} from './design';
import { sent, stubFetch } from '../test-support/fetchStub';

// Typecheck fails if a fixture lacks a field, has one of the wrong type, or has one the type doesn't declare.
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

test('design_ShouldTypeEveryFixture', () => {
  const list = typed<DesignMockupsDto>()(designMockups);
  const populated = typed<FeatureMockupsDto>()(featureMockups.populated);
  const empty = typed<FeatureMockupsDto>()(featureMockups.empty);
  typed<FeatureMockupsDto>()(featureMockups.shipped);
  const mockupFrame = typed<MockupFrameDto>()(frame);
  typed<ScreenMockupRequest>()(request.on);
  typed<ScreenMockupRequest>()(request.off);
  const wire = typed<MockupLabel[]>()(labels);

  expect(list.counts.all).toBe(list.features.length);
  expect(list.features[0]?.screens[0]?.dark?.name).toBe('dashboard-dark.png');
  expect(populated.screens).toHaveLength(2);
  expect(empty.lastAddedLabel).toBeNull();
  expect(mockupFrame.baseUrl).toMatch(/^\/api\/mockups\/.+\/$/);
  expect(wire).toEqual(['proposed', 'inProgress', 'shipped', 'dropped']);
});

test('MockupsDtos_WhenDemoIsSetOrNull_ShouldRoundTrip', () => {
  const link = { pageUrl: '/p/SHIP/items/SHIP-105/demo', durationLabel: '4:12' };

  expect(designMockups.features.map((feature) => feature.demo)).toEqual([null, link]);
  expect(featureMockups.populated.demo).toBeNull();
  expect(featureMockups.shipped.demo).toEqual(link);
});

test('apiErrorCodes_ShouldIncludeDesignDisabled', () => {
  expect(apiErrorCodes).toContain('design_disabled');
});

test('apiErrorCodes_ShouldIncludeTheDesignReviewCodes', () => {
  expect(apiErrorCodes).toEqual(
    expect.arrayContaining(['design_review_disabled', 'not_a_design', 'design_agent_busy']),
  );
});

describe('design client', () => {
  afterEach(() => vi.unstubAllGlobals());
  const json = (body: unknown) =>
    stubFetch(
      new Response(JSON.stringify(body), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    );

  test('fetchDesignMockups_ShouldGetTheProjectsMockups', async () => {
    const fetchStub = json(designMockups);

    await fetchDesignMockups('proj');

    expect(sent(fetchStub).url).toBe('/api/projects/proj/design/mockups');
    expect(sent(fetchStub).method).toBe('GET');
  });

  test('fetchFeatureMockups_ShouldGetOneFeaturesMockups', async () => {
    const fetchStub = json(featureMockups.populated);

    await fetchFeatureMockups('proj', 'SHIP-104');

    expect(sent(fetchStub).url).toBe('/api/projects/proj/design/mockups/SHIP-104');
    expect(sent(fetchStub).method).toBe('GET');
  });

  test('createMockupFrame_ShouldPostToTheFrameRoute', async () => {
    const fetchStub = json(frame);

    await createMockupFrame('proj', 'SHIP-104');

    expect(sent(fetchStub).url).toBe('/api/projects/proj/design/mockups/SHIP-104/frame');
    expect(sent(fetchStub).method).toBe('POST');
  });

  test('setScreenMockup_ShouldPostTheMarkToTheAttachment', async () => {
    const fetchStub = json(attachments.attachments[0]);

    await setScreenMockup('att-1', true);

    expect(sent(fetchStub).url).toBe('/api/attachments/att-1/screen-mockup');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(request.on);
  });

  const system: DesignSystemDto = {
    status: 'noManifest',
    source: null,
    problem: null,
    setupPrompt: 'Add a manifest.',
    system: null,
  };

  test('fetchDesignSystem_ShouldGetTheSystemRoute', async () => {
    const fetchStub = json(system);

    const got = await fetchDesignSystem('proj');

    expect(sent(fetchStub).url).toBe('/api/projects/proj/design/system');
    expect(sent(fetchStub).method).toBe('GET');
    expect(got.status).toBe('noManifest');
  });

  test('readDesignSystem_ShouldPostToTheReadRoute', async () => {
    const fetchStub = json(system);

    await readDesignSystem('proj');

    expect(sent(fetchStub).url).toBe('/api/projects/proj/design/system/read');
    expect(sent(fetchStub).method).toBe('POST');
  });

  test('addDesignCheckStory_ShouldPostToTheChecksStoryRoute', async () => {
    const fetchStub = json({ key: 'SHIP-9' });

    const story = await addDesignCheckStory('proj', '3.1');

    expect(sent(fetchStub).url).toBe('/api/projects/proj/design/system/checks/3.1/story');
    expect(sent(fetchStub).method).toBe('POST');
    expect(story.key).toBe('SHIP-9');
  });

  test('designEnums_ShouldBeCamelCaseWords', () => {
    const statuses: DesignSystemStatus[] = [
      'noRepository',
      'notRead',
      'unreadable',
      'noManifest',
      'broken',
      'ok',
      'stale',
    ];
    const states: DesignCheckState[] = ['pass', 'fail', 'claimed', 'notReported'];
    expect(statuses).toHaveLength(7);
    expect(states).toHaveLength(4);
  });
});

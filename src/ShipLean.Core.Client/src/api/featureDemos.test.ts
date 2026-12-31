import { afterEach, describe, expect, test, vi } from 'vitest';
import notFinishedDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-not-finished.json';
import noneDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-none.json';
import waitingDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-waiting.json';
import workingDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-working.json';
import failedDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-failed.json';
import beforeReopenDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-before-reopen.json';
import noConnectionDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-no-connection.json';
import remakingDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-remaking.json';
import requestedDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-requested.json';
import requesterLeftDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-requester-left.json';
import remakeFailedDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-remake-failed.json';
import readyDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-ready.json';
import nestedDemo from '../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-nested.json';
import {
  createFeatureDemo,
  FEATURE_DEMO_STATUSES,
  fetchFeatureDemo,
  retryFeatureDemoYouTube,
  type FeatureDemoDto,
} from './featureDemos';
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

test('FeatureDemoDto_WhenSerialised_ShouldMatchEachFixture', () => {
  const demos = [
    typed<FeatureDemoDto>()(notFinishedDemo),
    typed<FeatureDemoDto>()(noneDemo),
    typed<FeatureDemoDto>()(waitingDemo),
    typed<FeatureDemoDto>()(workingDemo),
    typed<FeatureDemoDto>()(failedDemo),
    typed<FeatureDemoDto>()(beforeReopenDemo),
    typed<FeatureDemoDto>()(noConnectionDemo),
    typed<FeatureDemoDto>()(remakingDemo),
    typed<FeatureDemoDto>()(requestedDemo),
    typed<FeatureDemoDto>()(requesterLeftDemo),
    typed<FeatureDemoDto>()(remakeFailedDemo),
    typed<FeatureDemoDto>()(readyDemo),
    typed<FeatureDemoDto>()(nestedDemo),
  ];

  expect(demos).toHaveLength(13);
  for (const demo of demos) {
    expect(FEATURE_DEMO_STATUSES).toContain(demo.status);
    const items = demo.covered.filter((item) => item.type !== 'feature');
    expect(items).toHaveLength(demo.total);
    expect(items.filter((item) => item.state.category === 'completed')).toHaveLength(demo.closed);
  }
});

describe('feature demo client', () => {
  afterEach(() => vi.unstubAllGlobals());
  const json = () =>
    stubFetch(
      new Response(JSON.stringify(readyDemo), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    );
  const path = '/api/projects/proj/work-items/by-key/SHIP-99/demo';

  test.each([
    ['fetch', fetchFeatureDemo, 'GET', path],
    ['create', createFeatureDemo, 'POST', path],
    ['retry', retryFeatureDemoYouTube, 'POST', `${path}/youtube/retry`],
  ])('featureDemoCall_When%s_ShouldUseItsRoute', async (_, call, method, url) => {
    const fetchStub = json();

    await call('proj', 'SHIP-99');

    expect(sent(fetchStub).url).toBe(url);
    expect(sent(fetchStub).method).toBe(method);
  });
});

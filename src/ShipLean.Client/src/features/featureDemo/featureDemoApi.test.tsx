import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, useEffect } from 'react';
import { createRoot } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';

type Handler = (event: object) => void;
const events = new Map<string, Handler>();
vi.mock('../../realtime', () => ({
  registerInvalidation: (type: string, handler: Handler) => {
    events.set(type, handler);
    return () => events.delete(type);
  },
}));
// Each read stays open until the test answers it.
const reads: ((answer: object) => void)[] = [];
vi.mock('@shiplean/core/api/featureDemos', () => ({
  fetchFeatureDemo: () => new Promise((resolve) => reads.push(resolve)),
}));

const { useFeatureDemo, useFeatureDemoRealtime } = await import('./featureDemoApi');

let shownStatus: string | undefined;
function Screen({ sectionItemId }: { sectionItemId?: string }) {
  const status = useFeatureDemo('p1', 'SHIP-99').data?.status;
  useEffect(() => {
    shownStatus = status;
  }, [status]);
  useFeatureDemoRealtime('p1', 'SHIP-99', sectionItemId);
  return null;
}

const root = () => createRoot(document.createElement('div'));
let shown: ReturnType<typeof root>;

const run = (change: () => void) =>
  act(async () => {
    change();
    await vi.advanceTimersByTimeAsync(0);
  });
const answer = (status = 'ready') => run(() => reads.at(-1)?.({ featureKey: 'SHIP-99', status }));
const emit = (type: string, featureId = 'f-99') =>
  events.get(type)?.({ type, projectId: 'p1', clientId: null, featureId });
const mount = (sectionItemId?: string) =>
  run(() =>
    shown.render(
      <QueryClientProvider client={new QueryClient()}>
        <Screen sectionItemId={sectionItemId} />
      </QueryClientProvider>,
    ),
  );
const screens = [
  ['Page', undefined],
  ['Section', 'f-99'],
] as const;

beforeEach(() => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  reads.length = 0;
  events.clear();
  shown = root();
});
afterEach(() => {
  act(() => shown.unmount());
  vi.useRealTimers();
});

test.each(screens)(
  'FeatureDemo%s_WhenABurstOfEventsArrives_ShouldReadNoMoreThanTwice',
  async (_, sectionItemId) => {
    await mount(sectionItemId);
    await answer();

    await run(() => {
      for (let i = 0; i < 20; i++) emit('featureDemoChanged');
    });
    expect(reads).toHaveLength(2);
    await answer();
    await answer();

    // The page's own read, the one in flight and the one queued behind it.
    expect(reads).toHaveLength(3);
  },
);

test.each([
  'featureDemoChanged',
  'workItemCreated',
  'workItemUpdated',
  'workItemMoved',
  'workItemRemoved',
])('FeatureDemoPage_When%sArrives_ShouldReadAgain', async (type) => {
  await mount();
  await answer();

  await run(() => emit(type));

  expect(reads).toHaveLength(2);
});

test('FeatureDemoSection_WhenAWorkItemOrAnotherFeatureChanges_ShouldNotReadAgain', async () => {
  await mount('f-99');
  await answer('working');

  await run(() => {
    for (const type of ['Created', 'Updated', 'Moved', 'Removed']) emit(`workItem${type}`);
    emit('featureDemoChanged', 'f-100');
  });
  expect(reads).toHaveLength(1);

  await run(() => emit('featureDemoChanged'));
  expect(reads).toHaveLength(2);
});

for (const [screen, sectionItemId] of screens) {
  for (const type of ['agentSessionChanged', 'attachmentsChanged']) {
    test.each([
      ['requested', 2],
      ['working', 2],
      ['ready', 1],
      ['failed', 1],
    ] as const)(
      `FeatureDemo${screen}_When${type}ArrivesAndStatusIs%s_ShouldHaveRead%i`,
      async (status, expected) => {
        await mount(sectionItemId);
        await answer(status);

        await run(() => emit(type));

        expect(reads).toHaveLength(expected);
      },
    );
  }
}

test.each(screens)(
  'FeatureDemo%s_WhenChangedWhileAReadIsInFlight_ShouldCatchUp',
  async (_, sectionItemId) => {
    await mount(sectionItemId);
    await answer('working');
    await run(() => emit('featureDemoChanged'));

    await run(() => emit('featureDemoChanged'));
    await answer('working');
    await answer('ready');

    expect(reads).toHaveLength(3);
    expect(shownStatus).toBe('ready');
  },
);

test.each(screens)(
  'FeatureDemo%s_WhenChangedDuringTheFirstRead_ShouldReadOnceMore',
  async (_, sectionItemId) => {
    await mount(sectionItemId);

    await run(() => emit('featureDemoChanged'));
    await answer('working');
    await answer('ready');

    expect(reads).toHaveLength(2);
    expect(shownStatus).toBe('ready');
  },
);

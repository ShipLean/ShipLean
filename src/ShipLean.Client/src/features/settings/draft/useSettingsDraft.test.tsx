import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, useEffect } from 'react';
import { createRoot } from 'react-dom/client';
import { expect, test, vi } from 'vitest';
import { ApiRequestError } from '@shiplean/core/api/client';
import type { ProjectSettingsDto, ProjectSettingsPut } from '@shiplean/core/api/projects';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';

const puts: ProjectSettingsPut[] = [];
let refusal: Error | undefined;
vi.mock('../settingsApi', () => ({
  projectSettingsKey: (id: string) => ['projects', id, 'settings'],
  saveProjectSettings: (_id: string, put: ProjectSettingsPut) => {
    puts.push(put);
    return refusal === undefined ? Promise.resolve(teammate) : Promise.reject(refusal);
  },
}));

const { useSettingsDraft } = await import('./useSettingsDraft');

const user = (id: string) => ({
  id,
  name: id,
  initials: 'X',
  avatarColour: '#000',
  photoUrl: null,
});
const loaded: ProjectSettingsDto = {
  general: {
    key: 'SHIP',
    name: 'Storefront',
    description: '',
    workingDays: [1, 2, 3, 4, 5],
    agentConnectionId: null,
    repoUrl: null,
    repoBaseBranch: null,
    holidayCountry: null,
    agentConnections: [],
    bugSeverityWeights: { 1: 8, 2: 4, 3: 2, 4: 1 },
    uiSourceFolders: [],
    meetingsEnabled: false,
    sprintsEnabled: true,
    designEnabled: false,
    designReviewEnabled: false,
    ritualsEnabled: false,
    findingsEnabled: false,
    findingsAppName: null,
  },
  members: [{ user: user('joel'), email: 'joel@x', role: 'admin', status: 'active' }],
  sprints: { velocityWindow: 3, velocityOverride: null, sprintNaming: 'number' },
  states: WORK_ITEM_TYPE_IDS.flatMap((type) => [
    {
      id: `${type}-new`,
      type,
      name: 'New',
      category: 'proposed' as const,
      order: 1,
      itemCount: 0,
    },
    {
      id: `${type}-done`,
      type,
      name: 'Done',
      category: 'completed' as const,
      order: 2,
      itemCount: 0,
    },
  ]),
};
const teammate: ProjectSettingsDto = {
  ...loaded,
  general: { ...loaded.general, workingDays: [1, 2, 3, 4, 5, 6] },
  members: [
    ...loaded.members,
    { user: user('lee'), email: 'lee@x', role: 'member', status: 'active' },
  ],
};

const seen: { hook?: ReturnType<typeof useSettingsDraft> } = {};
function Probe({ settings }: { settings: ProjectSettingsDto }) {
  const current = useSettingsDraft('p1', settings);
  useEffect(() => {
    seen.hook = current;
  });
  return null;
}

test('save_WhenTeammateSavedWhileDirty_ShouldKeepTheirChangesAndSendMine', async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const client = new QueryClient();
  const root = createRoot(document.createElement('div'));
  const render = (settings: ProjectSettingsDto) =>
    act(() =>
      root.render(
        <QueryClientProvider client={client}>
          <Probe settings={settings} />
        </QueryClientProvider>,
      ),
    );
  render(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, name: 'Storefront Plus' })));
  render(teammate);
  expect(seen.hook?.stale).toBe(true);
  expect(seen.hook?.changes.map((c) => c.label)).toEqual(['Name']);
  await act(async () => {
    await seen.hook?.save();
  });
  expect(puts).toHaveLength(1);
  expect(puts[0].general.name).toBe('Storefront Plus');
  expect(puts[0].members.map((m) => m.email)).toEqual(['joel@x', 'lee@x']);
  expect(puts[0].general.workingDays).toEqual([1, 2, 3, 4, 5, 6]);
});

test('rebase_WhenOnlyItemCountsChangedWhileDirty_ShouldTakeTheCountsWithoutTheStaleNotice', () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const client = new QueryClient();
  const root = createRoot(document.createElement('div'));
  const render = (settings: ProjectSettingsDto) =>
    act(() =>
      root.render(
        <QueryClientProvider client={client}>
          <Probe settings={settings} />
        </QueryClientProvider>,
      ),
    );
  render(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, name: 'Storefront Plus' })));
  render({
    ...loaded,
    states: loaded.states.map((s) => ({ ...s, itemCount: 9 })),
  });
  expect(seen.hook?.stale).toBe(false);
  expect(seen.hook?.draft.name).toBe('Storefront Plus');
});

function mountProbe(settings: ProjectSettingsDto) {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const client = new QueryClient();
  const root = createRoot(document.createElement('div'));
  act(() =>
    root.render(
      <QueryClientProvider client={client}>
        <Probe settings={settings} />
      </QueryClientProvider>,
    ),
  );
  return client;
}

const refused = (field: string | undefined) =>
  new ApiRequestError('Rituals need an agent connection.', 400, 'validation', {
    error: 'Rituals need an agent connection.',
    code: 'validation',
    field,
  });

test('save_WhenServerRefusesTheRitualsSwitch_ShouldPutTheErrorOnItsField', async () => {
  mountProbe(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, ritualsEnabled: true })));
  refusal = refused('ritualsEnabled');
  let result: Awaited<ReturnType<NonNullable<typeof seen.hook>['save']>> | undefined;
  await act(async () => {
    result = await seen.hook?.save();
  });
  refusal = undefined;

  const expected = [
    { tab: 'rituals', field: 'ritualsEnabled', message: 'Rituals need an agent connection.' },
  ];
  expect(result).toEqual({ ok: false, errors: expected });
  expect(seen.hook?.errors).toEqual(expected);
  expect(seen.hook?.saveError).toBeUndefined();
});

test('save_WhenRitualsErrorShownAndSavedAgain_ShouldClearItOnSuccess', async () => {
  mountProbe(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, ritualsEnabled: true })));
  refusal = refused('ritualsEnabled');
  await act(async () => {
    await seen.hook?.save();
  });
  refusal = undefined;
  await act(async () => {
    await seen.hook?.save();
  });

  expect(seen.hook?.errors).toEqual([]);
});

test('save_WhenServerRefusesAnotherField_ShouldKeepItAsTheSaveMessage', async () => {
  mountProbe(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, ritualsEnabled: true })));
  refusal = refused(undefined);
  await act(async () => {
    await seen.hook?.save();
  });
  refusal = undefined;

  expect(seen.hook?.errors).toEqual([]);
  expect(seen.hook?.saveError).toBe('Rituals need an agent connection.');
});

test('save_WhenTheConnectionDrops_ShouldSaySoAndReadTheProjectsAgain', async () => {
  const client = mountProbe(loaded);
  const invalidate = vi.spyOn(client, 'invalidateQueries');
  act(() => seen.hook?.setDraft((d) => ({ ...d, name: 'Storefront Plus' })));
  refusal = new TypeError('Failed to fetch');
  let result: unknown;
  await act(async () => {
    result = await seen.hook?.save();
  });
  refusal = undefined;

  expect(result).toEqual({ ok: false, errors: [] });
  expect(seen.hook?.saveError).toBe(
    'The connection was lost, so the settings may or may not have been saved. Check them before you save again.',
  );
  expect(invalidate).toHaveBeenCalledWith({ queryKey: ['projects'] });
  expect(seen.hook?.saving).toBe(false);
});

test('save_WhenCalledTwiceAtOnce_ShouldSendOnePut', async () => {
  mountProbe(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, name: 'Storefront Plus' })));
  const before = puts.length;

  await act(async () => {
    await Promise.all([seen.hook?.save(), seen.hook?.save()]);
  });

  expect(puts.length - before).toBe(1);
});

test('rebase_WhenTheSaveOfALostAnswerWentThrough_ShouldTakeTheMessagesAway', async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const client = new QueryClient();
  const root = createRoot(document.createElement('div'));
  const render = (settings: ProjectSettingsDto) =>
    act(() =>
      root.render(
        <QueryClientProvider client={client}>
          <Probe settings={settings} />
        </QueryClientProvider>,
      ),
    );
  render(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, name: 'Storefront Plus' })));
  render(teammate);
  refusal = new TypeError('Failed to fetch');
  await act(async () => {
    await seen.hook?.save();
  });
  refusal = undefined;
  expect(seen.hook?.stale).toBe(true);
  expect(seen.hook?.saveError).toContain('The connection was lost');

  render({ ...teammate, general: { ...teammate.general, name: 'Storefront Plus' } });

  expect(seen.hook?.changes).toEqual([]);
  expect(seen.hook?.saveError).toBeUndefined();
  expect(seen.hook?.stale).toBe(false);
});

test('save_WhenServerRefusesTheAppName_ShouldPutTheErrorOnItsField', async () => {
  mountProbe(loaded);
  act(() => seen.hook?.setDraft((d) => ({ ...d, findingsEnabled: true })));
  refusal = refused('findingsAppName');
  await act(async () => {
    await seen.hook?.save();
  });
  refusal = undefined;

  expect(seen.hook?.errors).toEqual([
    { tab: 'general', field: 'findingsAppName', message: 'Rituals need an agent connection.' },
  ]);
  expect(seen.hook?.saveError).toBeUndefined();
});

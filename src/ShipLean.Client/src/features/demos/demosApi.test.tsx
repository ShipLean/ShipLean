import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { DemoAssetsDto, ProjectDemoSettingsDto } from '@shiplean/core/api/demos';
import { ApiRequestError } from '@shiplean/core/api/client';
import { assets, settingsWithAssets } from '../settings/demos/assets/ct/assetsData';

const calls = vi.hoisted(() => ({ reads: 0 }));
const writes = vi.hoisted(() => ({
  addDemoAsset: vi.fn(),
  editDemoAsset: vi.fn(),
  removeDemoAsset: vi.fn(),
  restoreDemoAsset: vi.fn(),
}));
vi.mock('@shiplean/core/api/demos', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/demos')>()),
  ...writes,
  fetchDemoSettings: vi.fn(async () => {
    calls.reads += 1;
    return (await import('../settings/demos/assets/ct/assetsData')).settingsWithoutAssets;
  }),
}));

const api = await import('./demosApi');
const projectId = 'p1';

type Hooks = {
  add: ReturnType<typeof api.useAddDemoAsset>;
  edit: ReturnType<typeof api.useEditDemoAsset>;
  remove: ReturnType<typeof api.useRemoveDemoAsset>;
  restore: ReturnType<typeof api.useRestoreDemoAsset>;
};
let hooks: Hooks;
// The Demos tab keeps the settings read open while its panels are on the screen.
function Probe() {
  api.useDemoSettings(projectId);
  hooks = {
    add: api.useAddDemoAsset(projectId),
    edit: api.useEditDemoAsset(projectId),
    remove: api.useRemoveDemoAsset(projectId),
    restore: api.useRestoreDemoAsset(projectId),
  };
  return null;
}

let root: Root;
let queryClient: QueryClient;
const cached = () =>
  queryClient.getQueryData<ProjectDemoSettingsDto>(api.demoSettingsKey(projectId));
const oneAsset: DemoAssetsDto = { maxBytes: assets.maxBytes, assets: assets.assets.slice(0, 1) };
const form = { name: 'Bed', kind: 'music', whenToUse: '', source: '' } as const;

beforeEach(() => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  calls.reads = 0;
  Object.values(writes).forEach((write) => write.mockReset());
  queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false, staleTime: Infinity } },
  });
  queryClient.setQueryData(api.demoSettingsKey(projectId), {
    ...settingsWithAssets,
    assets: { ...assets, assets: [] },
  });
  root = createRoot(document.createElement('div'));
  act(() => {
    root.render(
      <QueryClientProvider client={queryClient}>
        <Probe />
      </QueryClientProvider>,
    );
  });
});
afterEach(() => {
  act(() => root.unmount());
});

test.each([
  ['add', () => hooks.add.mutateAsync({ form }), writes.addDemoAsset],
  ['edit', () => hooks.edit.mutateAsync({ assetId: 'a1', form }), writes.editDemoAsset],
  ['remove', () => hooks.remove.mutateAsync('a1'), writes.removeDemoAsset],
  ['restore', () => hooks.restore.mutateAsync('a1'), writes.restoreDemoAsset],
] as const)(
  'useDemoAssetWrites_WhenYouCall_%s_ShouldFoldTheAnswerIntoTheSettings',
  async (_name, call, write) => {
    write.mockResolvedValue(oneAsset);

    await act(() => call());

    expect(cached()?.assets).toEqual(oneAsset);
    expect(cached()?.brand).toEqual(settingsWithAssets.brand);
    expect(calls.reads).toBe(0);
  },
);

test('useAddDemoAsset_ShouldPassTheFormAndItsOptionsOn', async () => {
  writes.addDemoAsset.mockResolvedValue(oneAsset);
  const signal = new AbortController().signal;

  await act(() => hooks.add.mutateAsync({ form, options: { signal } }));

  expect(writes.addDemoAsset).toHaveBeenCalledWith(projectId, form, { signal });
});

test('useEditDemoAsset_WhenTheUploadIsCancelled_ShouldReadTheSettingsAgain', async () => {
  writes.editDemoAsset.mockRejectedValue(
    Object.assign(new Error('cancelled'), { name: 'AbortError' }),
  );

  await act(() => hooks.edit.mutateAsync({ assetId: 'a1', form }).catch(() => undefined));

  expect(calls.reads).toBe(1);
  expect(cached()?.assets.assets).toEqual([]);
});

test('useAddDemoAsset_WhenTheUploadIsCancelled_ShouldReadTheSettingsAgain', async () => {
  writes.addDemoAsset.mockRejectedValue(
    Object.assign(new Error('cancelled'), { name: 'AbortError' }),
  );

  await act(() => hooks.add.mutateAsync({ form }).catch(() => undefined));

  expect(calls.reads).toBe(1);
});

test('useAddDemoAsset_WhenTheNetworkFails_ShouldReadTheSettingsAgain', async () => {
  writes.addDemoAsset.mockRejectedValue(
    new ApiRequestError('The upload failed. Check your connection.', 0, 'internal_error'),
  );

  await act(() => hooks.add.mutateAsync({ form }).catch(() => undefined));

  expect(calls.reads).toBe(1);
});

test('useEditDemoAsset_WhenTheNetworkFails_ShouldReadTheSettingsAgain', async () => {
  writes.editDemoAsset.mockRejectedValue(
    new ApiRequestError('The upload failed. Check your connection.', 0, 'internal_error'),
  );

  await act(() => hooks.edit.mutateAsync({ assetId: 'a1', form }).catch(() => undefined));

  expect(calls.reads).toBe(1);
});

test('useAddDemoAsset_WhenTheServerAnswersWithARefusal_ShouldNotReadTheSettings', async () => {
  writes.addDemoAsset.mockRejectedValue(new ApiRequestError('Refused.', 409, 'conflict'));

  await act(() => hooks.add.mutateAsync({ form }).catch(() => undefined));

  expect(calls.reads).toBe(0);
});

test('useEditDemoAsset_WhenTheServerRefuses_ShouldKeepTheCachedSettingsAndNotRead', async () => {
  writes.editDemoAsset.mockRejectedValue(
    new Error('This project already has an asset with that name.'),
  );

  await act(() => hooks.edit.mutateAsync({ assetId: 'a1', form }).catch(() => undefined));

  expect(calls.reads).toBe(0);
});

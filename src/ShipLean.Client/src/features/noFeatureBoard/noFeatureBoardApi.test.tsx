import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { useNoFeatureBoard } from './noFeatureBoardApi';

const reads = vi.hoisted(() => ({ paths: [] as string[] }));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api: {
    get: vi.fn(async (path: string) => {
      reads.paths.push(path);
      return {};
    }),
  },
}));

const handlers = vi.hoisted(() => new Map<string, () => void>());
vi.mock('../../realtime', () => ({
  registerInvalidation: (type: string, handler: () => void) => {
    handlers.set(type, handler);
    return () => handlers.delete(type);
  },
}));

function Screen() {
  useNoFeatureBoard('p1');
  return null;
}

let root: Root;
beforeEach(async () => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  reads.paths = [];
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  root = createRoot(document.createElement('div'));
  act(() => {
    root.render(
      <QueryClientProvider client={queryClient}>
        <Screen />
      </QueryClientProvider>,
    );
  });
  await act(() => vi.advanceTimersByTimeAsync(0));
});
afterEach(() => {
  act(() => root.unmount());
  vi.useRealTimers();
});

test('useNoFeatureBoard_WhenAnItemChanges_ShouldReadTheBoardAgain', async () => {
  await act(async () => {
    handlers.get('workItemUpdated')?.();
    await vi.advanceTimersByTimeAsync(0);
  });

  expect(reads.paths).toEqual([
    '/api/projects/p1/no-feature-board',
    '/api/projects/p1/no-feature-board',
  ]);
});

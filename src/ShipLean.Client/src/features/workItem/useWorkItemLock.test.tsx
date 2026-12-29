import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot } from 'react-dom/client';
import { expect, test, vi } from 'vitest';

const handlers: [string, (event: { workItemId: string; locked: boolean }) => void][] = [];
vi.mock('../../realtime', () => ({
  registerInvalidation: (type: string, handler: (typeof handlers)[number][1]) => {
    handlers.push([type, handler]);
    return () => {};
  },
}));

const { useWorkItem, workItemKey } = await import('./workItemApi');

function Probe() {
  useWorkItem('p1', 'SHIP-141');
  return null;
}

test('useWorkItem_WhenStateLockChangedNamesAnotherItem_ShouldNotRefetch', () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const client = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
  client.setQueryData(workItemKey('p1', 'SHIP-141'), { id: 'item-1' });
  const spy = vi.spyOn(client, 'invalidateQueries');
  const root = createRoot(document.createElement('div'));
  act(() =>
    root.render(
      <QueryClientProvider client={client}>
        <Probe />
      </QueryClientProvider>,
    ),
  );
  const handler = handlers.find(([type]) => type === 'stateLockChanged')?.[1];
  if (!handler) throw new Error('useWorkItem did not register stateLockChanged');

  handler({ workItemId: 'item-2', locked: true });
  expect(spy).not.toHaveBeenCalled();

  handler({ workItemId: 'item-1', locked: false });
  expect(spy).toHaveBeenCalledWith({ queryKey: workItemKey('p1', 'SHIP-141') });
  act(() => root.unmount());
});

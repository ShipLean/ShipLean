import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { createRoot } from 'react-dom/client';
import { expect, test, vi } from 'vitest';
import { useEstimateUnit } from './useEstimateUnit';

const server = vi.hoisted(() => ({ answer: null as ((projects: unknown) => void) | null }));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api: {
    get: vi.fn(
      () =>
        new Promise((resolve) => {
          server.answer = resolve;
        }),
    ),
  },
}));

function Unit() {
  return <>{useEstimateUnit('p1')}</>;
}

test('UseEstimateUnit_WhileLoading_ShouldBePointsAndThenTheProjectsUnit', async () => {
  const host = document.body.appendChild(document.createElement('div'));
  const root = createRoot(host);
  root.render(
    <QueryClientProvider client={new QueryClient()}>
      <Unit />
    </QueryClientProvider>,
  );
  await vi.waitFor(() => expect(server.answer).not.toBeNull());
  expect(host.textContent).toBe('points');

  server.answer!([{ id: 'p1', estimateUnit: 'tokens' }]);

  await vi.waitFor(() => expect(host.textContent).toBe('tokens'));
  root.unmount();
});

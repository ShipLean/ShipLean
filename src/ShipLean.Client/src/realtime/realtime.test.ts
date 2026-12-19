import { HubConnectionBuilder } from '@microsoft/signalr';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { realtime } from './realtime';
import { fakeConnection } from './testing/fakeConnection';

const project = '0199a000-0000-7000-8000-000000000012';

beforeEach(() => vi.useFakeTimers());
afterEach(() => {
  realtime.dispose();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

test('realtime_WhenTheNetworkIsDown_ShouldKeepReconnecting', async () => {
  // Nothing answers: neither the hub's negotiate nor the API call that asks whether the session is over.
  const hub = fakeConnection();
  hub.spies.start.mockRejectedValue(
    new Error('Failed to complete negotiation with the server: TypeError: Failed to fetch'),
  );
  vi.spyOn(HubConnectionBuilder.prototype, 'build').mockReturnValue(hub.connection as never);
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')));

  realtime.setProject(project);
  await vi.advanceTimersByTimeAsync(20_000);

  expect(hub.spies.start.mock.calls.length).toBeGreaterThan(2);
});

import { afterEach, expect, test, vi } from 'vitest';
import { getEstimateSwitch } from './estimates';
import { ok, sent, stubFetch } from '../test-support/fetchStub';

afterEach(() => {
  vi.unstubAllGlobals();
});

test('getEstimateSwitch_WhenAsked_ShouldGetTheProjectsSwitchCounts', async () => {
  const fetchStub = stubFetch(ok({ taggedTasks: 12, pointedItems: 40 }));

  const counts = await getEstimateSwitch('p1');

  expect(sent(fetchStub)).toMatchObject({
    url: '/api/projects/p1/estimate-switch',
    method: 'GET',
  });
  expect(counts).toEqual({ taggedTasks: 12, pointedItems: 40 });
});

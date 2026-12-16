import { afterEach, expect, test, vi } from 'vitest';
import { postDescriptionTicketOpened } from './usageApi';
import { noContent, sent, stubFetch } from '../test-support/fetchStub';

afterEach(() => {
  vi.unstubAllGlobals();
});

test('postDescriptionTicketOpened POSTs no ticket key', async () => {
  const fetchStub = stubFetch(noContent());
  await postDescriptionTicketOpened('p/1');
  expect(sent(fetchStub)).toEqual({
    url: '/api/projects/p%2F1/usage/description-ticket-opened',
    method: 'POST',
    body: {},
  });
});

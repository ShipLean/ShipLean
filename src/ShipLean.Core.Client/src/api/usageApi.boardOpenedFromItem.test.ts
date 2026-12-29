import { afterEach, expect, test, vi } from 'vitest';
import { postBoardOpenedFromItem } from './usageApi';
import { noContent, sent, stubFetch } from '../test-support/fetchStub';

afterEach(() => {
  vi.unstubAllGlobals();
});

test('postBoardOpenedFromItem POSTs where the link was', async () => {
  const fetchStub = stubFetch(noContent());
  await postBoardOpenedFromItem('p/1', 'epicFields');
  expect(sent(fetchStub)).toEqual({
    url: '/api/projects/p%2F1/usage/board-opened-from-item',
    method: 'POST',
    body: { from: 'epicFields' },
  });
});

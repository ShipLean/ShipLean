import { afterEach, describe, expect, it, vi } from 'vitest';
import { ok, sent, stubFetch } from '../test-support/fetchStub';
import { findingsKeys, getFindings } from './findings';

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('findings', () => {
  it('getFindings GETs the route with no query for all installations', async () => {
    const stub = stubFetch(ok());
    await getFindings('p/1');
    expect(sent(stub)).toEqual({
      url: '/api/projects/p%2F1/findings',
      method: 'GET',
      body: undefined,
    });
  });

  it('getFindings sends the chosen installation, encoded', async () => {
    const stub = stubFetch(ok());
    await getFindings('p', 'a.example:8443');
    expect(sent(stub).url).toBe('/api/projects/p/findings?installation=a.example%3A8443');
  });

  it('findingsKeys sit under the project with the installation', () => {
    expect(findingsKeys.view('p', null)).toEqual(['projects', 'p', 'findings', null]);
  });
});

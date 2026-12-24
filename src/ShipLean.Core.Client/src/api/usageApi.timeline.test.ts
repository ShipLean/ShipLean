import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  postBoardFilterOpened,
  postBoardHealthFiltered,
  postBoardTagFiltered,
  postBoardTagsDisplayed,
  postRetroThemeSheetOpened,
  postTimelineBarSelected,
  postTimelineOpened,
} from './usageApi';
import { noContent, sent, stubFetch } from '../test-support/fetchStub';

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('timeline usage', () => {
  it('postTimelineOpened POSTs where it was opened from', async () => {
    const fetchStub = stubFetch(noContent());
    await postTimelineOpened('p/1', 'feature');
    expect(sent(fetchStub)).toEqual({
      url: '/api/projects/p%2F1/usage/timeline-opened',
      method: 'POST',
      body: { from: 'feature' },
    });
  });

  it('postTimelineBarSelected POSTs an empty body', async () => {
    const fetchStub = stubFetch(noContent());
    await postTimelineBarSelected('p/1');
    expect(sent(fetchStub)).toEqual({
      url: '/api/projects/p%2F1/usage/timeline-bar-selected',
      method: 'POST',
      body: {},
    });
  });
});

describe('board filter usage', () => {
  it('postBoardFilterOpened POSTs the board level', async () => {
    const fetchStub = stubFetch(noContent());
    await postBoardFilterOpened('p/1', 'features');
    expect(sent(fetchStub)).toEqual({
      url: '/api/projects/p%2F1/usage/board-filter-opened',
      method: 'POST',
      body: { level: 'features' },
    });
  });

  it('postBoardHealthFiltered POSTs the chosen health', async () => {
    const fetchStub = stubFetch(noContent());
    await postBoardHealthFiltered('p/1', 'atRisk');
    expect(sent(fetchStub)).toEqual({
      url: '/api/projects/p%2F1/usage/board-health-filtered',
      method: 'POST',
      body: { health: 'atRisk' },
    });
  });

  it('postBoardTagFiltered POSTs the level and where the filter started', async () => {
    const fetchStub = stubFetch(noContent());
    await postBoardTagFiltered('p/1', { level: 'stories', from: 'card' });
    expect(sent(fetchStub)).toEqual({
      url: '/api/projects/p%2F1/usage/board-tag-filtered',
      method: 'POST',
      body: { level: 'stories', from: 'card' },
    });
  });

  it('postBoardTagsDisplayed POSTs the level and what the checkbox became', async () => {
    const fetchStub = stubFetch(noContent());
    await postBoardTagsDisplayed('p/1', { level: 'epics', shown: false });
    expect(sent(fetchStub)).toEqual({
      url: '/api/projects/p%2F1/usage/board-tags-displayed',
      method: 'POST',
      body: { level: 'epics', shown: false },
    });
  });
});

describe('retro theme sheet usage', () => {
  it('postRetroThemeSheetOpened POSTs which sheet opened', async () => {
    const fetchStub = stubFetch(noContent());
    await postRetroThemeSheetOpened('p/1', 'unthemed');
    expect(sent(fetchStub)).toEqual({
      url: '/api/projects/p%2F1/usage/retro-theme-sheet-opened',
      method: 'POST',
      body: { sheet: 'unthemed' },
    });
  });
});

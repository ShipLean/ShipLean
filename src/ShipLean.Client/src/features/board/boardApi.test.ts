import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, createElement } from 'react';
import { createRoot } from 'react-dom/client';
import { describe, expect, it, vi } from 'vitest';
import { boardRootKey, boardSearch, useBoard } from './boardApi';

const handlers = vi.hoisted(() => new Map<string, () => void>());
vi.mock('../../realtime', () => ({
  registerInvalidation: (type: string, handler: () => void) => {
    handlers.set(type, handler);
    return () => handlers.delete(type);
  },
}));

describe('useBoard', () => {
  it('Board_WhenStateLockChangedArrives_ShouldRefetch', () => {
    Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
    const client = new QueryClient({ defaultOptions: { queries: { enabled: false } } });
    const invalidate = vi.spyOn(client, 'invalidateQueries');
    function Probe() {
      useBoard('p1', 'b1', {});
      return null;
    }
    const root = createRoot(document.createElement('div'));
    act(() => root.render(createElement(QueryClientProvider, { client }, createElement(Probe))));

    handlers.get('stateLockChanged')?.();

    expect(invalidate).toHaveBeenCalledExactlyOnceWith({ queryKey: boardRootKey('p1', 'b1') });
    // An agent writes a line at a time: its session event must not reload the board.
    expect(handlers.has('agentSessionChanged')).toBe(false);
    act(() => root.unmount());
  });
});

describe('boardSearch', () => {
  it('puts the tags, untagged and match after health and before older, in that order', () => {
    expect(
      boardSearch({
        older: ['c2', 'c1'],
        tagMatch: 'all',
        tag: ['design', 'mobile'],
        health: 'atRisk',
        q: 'x',
      }),
    ).toBe('q=x&health=atRisk&tag=design&tag=mobile&match=all&older=c1&older=c2');
    expect(boardSearch({ tag: ['design'], untagged: true, health: 'none' })).toBe(
      'health=none&tag=design&untagged=true',
    );
  });

  it('encodes a tag that holds &, / and a space', () => {
    const search = boardSearch({ tag: ['R&D / branch:feat/1'] });
    expect(search).toBe('tag=R%26D+%2F+branch%3Afeat%2F1');
    expect(new URLSearchParams(search).getAll('tag')).toEqual(['R&D / branch:feat/1']);
  });

  it('leaves match out below two tags', () => {
    expect(boardSearch({ tagMatch: 'all' })).toBe('');
    expect(boardSearch({ tag: ['design'], tagMatch: 'all' })).toBe('tag=design');
    expect(boardSearch({ tag: ['a', 'b'], tagMatch: 'all' })).toBe('tag=a&tag=b&match=all');
  });
});

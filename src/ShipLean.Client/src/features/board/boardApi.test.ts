import { describe, expect, it } from 'vitest';
import { boardSearch } from './boardApi';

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

import { describe, expect, it } from 'vitest';
import type { BoardColumnDto } from '@shiplean/core/api/views';
import type { BoardFilterQuery } from '../boardApi';
import {
  clearTags,
  filterCount,
  hasTag,
  hiddenCards,
  pickedTags,
  setTagMatch,
  toggled,
  toggleTag,
  toggleUntagged,
} from './filterQuery';

describe('filterCount', () => {
  it('counts each part of the filter once, however many people it names', () => {
    expect(filterCount({})).toBe(0);
    expect(filterCount({ q: 'login', assignee: ['a', 'b'], sprint: 's1' })).toBe(3);
    expect(filterCount({ q: '', owner: [] })).toBe(0);
  });

  it('counts tags and No tags together as one part, and the switch as none', () => {
    expect(filterCount({ tag: ['a', 'b'], untagged: true })).toBe(1);
    expect(filterCount({ tag: ['a'], q: 'x' })).toBe(2);
    expect(filterCount({ untagged: true })).toBe(1);
    expect(filterCount({ tagMatch: 'all' })).toBe(0);
  });
});

describe('toggled', () => {
  it('adds an id, removes it again and drops an empty list', () => {
    expect(toggled(undefined, 'a')).toEqual(['a']);
    expect(toggled(['a'], 'b')).toEqual(['a', 'b']);
    expect(toggled(['a', 'b'], 'a')).toEqual(['b']);
    expect(toggled(['a'], 'a')).toBeUndefined();
  });
});

describe('hiddenCards', () => {
  it('adds the hidden cards of every column', () => {
    const columns = [
      { hiddenCount: 2 },
      { hiddenCount: 0 },
      { hiddenCount: 3 },
    ] as BoardColumnDto[];
    expect(hiddenCards(columns)).toBe(5);
  });
});

describe('tag functions', () => {
  const on: BoardFilterQuery = { q: 'x', tag: ['Design', 'mobile'], tagMatch: 'all' };
  const frozen = (filter: BoardFilterQuery) => structuredClone(filter);

  it('hasTag ignores case', () => {
    expect(hasTag(on, 'design')).toBe(true);
    expect(hasTag(on, 'MOBILE')).toBe(true);
    expect(hasTag(on, 'mcp')).toBe(false);
    expect(hasTag({}, 'design')).toBe(false);
  });

  it('toggleTag turns a tag on as spelled, off ignoring case, and drops an empty list', () => {
    expect(toggleTag({}, 'Design')).toEqual({ tag: ['Design'] });
    expect(toggleTag({ tag: ['Design'], q: 'x' }, 'mcp')).toEqual({
      tag: ['Design', 'mcp'],
      q: 'x',
    });
    expect(toggleTag({ tag: ['Design', 'mcp'] }, 'DESIGN')).toEqual({ tag: ['mcp'] });
    expect(toggleTag({ tag: ['Design'] }, 'design')).toEqual({});
    expect('tag' in toggleTag({ tag: ['Design'] }, 'design')).toBe(false);
  });

  it('toggleUntagged turns No tags on and off, and stays off while the switch is on All', () => {
    expect(toggleUntagged({ q: 'x' })).toEqual({ q: 'x', untagged: true });
    expect(toggleUntagged({ untagged: true })).toEqual({});
    expect(toggleUntagged({ tag: ['a'], tagMatch: 'all' })).toEqual({
      tag: ['a'],
      tagMatch: 'all',
    });
    expect(toggleUntagged({ untagged: true, tagMatch: 'all' })).toEqual({ tagMatch: 'all' });
  });

  it('setTagMatch sets All, drops No tags for it, and clears the switch for Any', () => {
    expect(setTagMatch({ tag: ['a', 'b'], untagged: true }, 'all')).toEqual({
      tag: ['a', 'b'],
      tagMatch: 'all',
    });
    expect(setTagMatch(on, 'any')).toEqual({ q: 'x', tag: ['Design', 'mobile'] });
    expect('tagMatch' in setTagMatch(on, 'any')).toBe(false);
    expect(setTagMatch({ untagged: true }, 'any')).toEqual({ untagged: true });
  });

  it('clearTags drops tags and No tags and keeps the switch and the rest', () => {
    expect(clearTags({ ...on, untagged: undefined })).toEqual({ q: 'x', tagMatch: 'all' });
    expect(clearTags({ tag: ['a'], untagged: true, sprint: 's' })).toEqual({ sprint: 's' });
    expect(clearTags({})).toEqual({});
  });

  it('pickedTags counts the tags plus one for No tags', () => {
    expect(pickedTags({})).toBe(0);
    expect(pickedTags({ tag: ['a', 'b'], untagged: true })).toBe(3);
    expect(pickedTags({ tagMatch: 'all' })).toBe(0);
  });

  it('none of them changes its input', () => {
    const input: BoardFilterQuery = { tag: ['Design'], untagged: true, tagMatch: 'all', q: 'x' };
    const before = frozen(input);
    toggleTag(input, 'design');
    toggleTag(input, 'new');
    toggleUntagged(input);
    setTagMatch(input, 'any');
    setTagMatch(input, 'all');
    clearTags(input);
    expect(input).toEqual(before);
    expect(input.tag).toEqual(['Design']);
  });
});

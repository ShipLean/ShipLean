import { describe, expect, it } from 'vitest';
import { matchRoute } from '../../../routes';
import { sameScreenIn } from '../../shell/sameScreenIn';
import type { BoardFilterQuery } from '../boardApi';
import { readFilter, writeFilter } from './filterAddress';

const read = (search: string, level: 'stories' | 'features' | 'epics') =>
  readFilter(new URLSearchParams(search), level);

const roundTrip = (filter: BoardFilterQuery, level: 'stories' | 'features' | 'epics') =>
  readFilter(writeFilter(new URLSearchParams(), filter), level);

describe('filterAddress', () => {
  it('keeps every part of a Stories filter through the address', () => {
    const filter: BoardFilterQuery = {
      q: 'login page',
      assignee: ['u1', 'none'],
      sprint: 's1',
      tag: ['Mobile', 'a & b/c+d e'],
      untagged: true,
    };
    expect(roundTrip(filter, 'stories')).toEqual(filter);
  });

  it('keeps every part of a Features filter through the address', () => {
    const filter: BoardFilterQuery = {
      q: 'x',
      owner: ['u1', 'u2'],
      epic: 'e1',
      health: 'atRisk',
      tag: ['branch:feat/1626-mobile-design-gaps'],
      tagMatch: 'all',
    };
    expect(roundTrip(filter, 'features')).toEqual(filter);
  });

  it('keeps every part of an Epics filter through the address', () => {
    const filter: BoardFilterQuery = { q: 'x', owner: ['none'], tag: ['One', 'Two'] };
    expect(roundTrip(filter, 'epics')).toEqual(filter);
  });

  it('keeps match=all in the address with one tag, so the switch stays where it was put', () => {
    const written = writeFilter(new URLSearchParams(), { tag: ['Mobile'], tagMatch: 'all' });
    expect(written.toString()).toBe('tag=Mobile&match=all');
    expect(readFilter(written, 'stories')).toEqual({ tag: ['Mobile'], tagMatch: 'all' });
  });

  it('writes a tag with an ampersand, a slash, a plus and a space so it reads back as typed', () => {
    const written = writeFilter(new URLSearchParams(), { tag: ['R&D/a+b c'] });
    expect(written.toString()).toBe('tag=R%26D%2Fa%2Bb+c');
    expect(readFilter(new URLSearchParams(written.toString()), 'epics').tag).toEqual(['R&D/a+b c']);
  });

  it('keeps the parameters that are not the filter, item and settings among them', () => {
    const start = new URLSearchParams('item=SHIP-1&q=old&settings=columns&tag=Old');
    const written = writeFilter(start, { q: 'new' });
    expect(written.get('item')).toBe('SHIP-1');
    expect(written.get('settings')).toBe('columns');
    expect(written.get('q')).toBe('new');
    expect(written.has('tag')).toBe(false);
  });

  it('leaves the input alone', () => {
    const start = new URLSearchParams('q=old');
    writeFilter(start, { q: 'new' });
    expect(start.toString()).toBe('q=old');
  });

  it('writes nothing for an empty filter', () => {
    expect(writeFilter(new URLSearchParams('q=a&tag=b&match=all'), {}).toString()).toBe('');
  });

  it('drops what the level has no control for', () => {
    const all =
      'q=k&assignee=u1&owner=u2&sprint=s1&epic=e1&health=blocked&tag=T&untagged=true&match=any';
    expect(read(all, 'stories')).toEqual({
      q: 'k',
      assignee: ['u1'],
      sprint: 's1',
      tag: ['T'],
      untagged: true,
    });
    expect(read(all, 'features')).toEqual({
      q: 'k',
      owner: ['u2'],
      epic: 'e1',
      health: 'blocked',
      tag: ['T'],
      untagged: true,
    });
    expect(read(all, 'epics')).toEqual({ q: 'k', owner: ['u2'], tag: ['T'], untagged: true });
  });

  it('drops a health that is not one of the three, and accepts none', () => {
    expect(read('health=great', 'features')).toEqual({});
    expect(read('health=none', 'features')).toEqual({ health: 'none' });
  });

  it('keeps the first spelling of a tag listed twice in different case', () => {
    expect(read('tag=old&tag=OLD&tag=Other&tag=old', 'stories').tag).toEqual(['old', 'Other']);
  });

  it('trims each tag, and treats tags that differ only in spaces and case as one', () => {
    expect(read('tag=+Mobile+&tag=mobile', 'stories').tag).toEqual(['Mobile']);
  });

  it('drops blank values', () => {
    expect(read('q=+&assignee=&assignee=u1&sprint=%20&tag=&tag=+&tag=A', 'stories')).toEqual({
      assignee: ['u1'],
      tag: ['A'],
    });
    expect(read('owner=&epic=&health=', 'features')).toEqual({});
  });

  it('drops untagged beside match=all, and untagged=false', () => {
    expect(read('tag=A&tag=B&untagged=true&match=all', 'stories')).toEqual({
      tag: ['A', 'B'],
      tagMatch: 'all',
    });
    expect(read('untagged=true&match=ALL', 'stories')).toEqual({ tagMatch: 'all' });
    expect(read('untagged=false', 'stories')).toEqual({});
    expect(read('match=sideways', 'stories')).toEqual({});
  });

  it('is dropped from a project switch: the picker keeps only the route query', () => {
    const route = matchRoute('/p/SHIP/boards/stories', '?tag=Mobile&q=x&assignee=u1&item=SHIP-2');
    expect(sameScreenIn(route, 'PAY')).toBe('/p/PAY/boards/stories');
  });
});

describe('filterAddress with sprints off', () => {
  const params = () => new URLSearchParams('q=login&sprint=sprint-24');

  it('readFilter_WhenSprintsOff_ShouldDropTheSprint', () => {
    expect(readFilter(params(), 'stories', false)).toEqual({ q: 'login' });
    expect(readFilter(params(), 'stories', true)).toEqual({ q: 'login', sprint: 'sprint-24' });
  });
});

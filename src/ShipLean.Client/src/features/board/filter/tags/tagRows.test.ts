import { describe, expect, it } from 'vitest';
import { tagRows } from './tagRows';

const tags = [
  { name: 'design', count: 5 },
  { name: 'mobile', count: 4 },
  { name: 'branch:feat/1', count: 1 },
  { name: 'agents', count: 1 },
  { name: 'branch:fix/2', count: 1 },
  { name: 'area:web', count: 1 },
];

describe('tagRows', () => {
  it('keeps the servers order, with the tags that have a prefix in a group each', () => {
    const rows = tagRows(tags, [], '');
    expect(rows.loose.map((row) => row.name)).toEqual(['design', 'mobile', 'agents']);
    expect(rows.groups.map((group) => [group.prefix, group.rows.length])).toEqual([
      ['branch', 2],
      ['area', 1],
    ]);
  });

  it('opens a group while a tag in it is picked or the text finds a tag in it', () => {
    expect(tagRows(tags, [], '').groups.every((group) => !group.open)).toBe(true);
    const picked = tagRows(tags, ['BRANCH:fix/2'], '');
    expect(picked.groups.map((group) => group.open)).toEqual([true, false]);
    const found = tagRows(tags, [], 'FEAT');
    expect(found.loose).toEqual([]);
    expect(found.groups.map((group) => [group.prefix, group.open, group.rows.length])).toEqual([
      ['branch', true, 1],
    ]);
  });

  it('keeps a picked tag no card has any more, ticked, with 0', () => {
    const rows = tagRows(tags, ['old', 'branch:gone'], '');
    expect(rows.loose.at(-1)).toEqual({ name: 'old', count: 0, picked: true });
    expect(rows.groups[0].rows.at(-1)).toEqual({ name: 'branch:gone', count: 0, picked: true });
    expect(rows.groups[0].open).toBe(true);
  });

  it('matches a picked tag ignoring case, without listing it twice', () => {
    const rows = tagRows(tags, ['Design'], '');
    expect(rows.loose.filter((row) => row.name.toLowerCase() === 'design')).toEqual([
      { name: 'design', count: 5, picked: true },
    ]);
  });

  it('says nothing was found when no tag matches', () => {
    expect(tagRows(tags, [], 'payments').found).toBe(false);
    expect(tagRows(tags, [], 'des').found).toBe(true);
  });

  it('puts Branch:a and branch:b in one group, named by the spelling the server lists first', () => {
    const mixed = [
      { name: 'Branch:a', count: 3 },
      { name: 'branch:b', count: 2 },
      { name: 'BRANCH:c', count: 1 },
    ];
    const rows = tagRows(mixed, [], '');
    expect(rows.groups.map((group) => [group.prefix, group.rows.length])).toEqual([['Branch', 3]]);
    const later = tagRows([...mixed].reverse(), [], '');
    expect(later.groups.map((group) => group.prefix)).toEqual(['BRANCH']);
  });
});

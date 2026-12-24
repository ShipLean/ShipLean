import { describe, expect, it } from 'vitest';
import { card } from './fixtures';
import { countTags } from './countTags';

const tagged = (key: string, ...names: string[]) =>
  card({ key, tags: names.map((name) => ({ name, colour: null })) });

describe('countTags', () => {
  it('counts a card once for a tag, however many spellings it holds', () => {
    expect(countTags([tagged('A-1', 'Design', 'design'), tagged('A-2', 'design')])).toEqual([
      { name: 'Design', count: 2 },
    ]);
  });

  it('names a tag by the spelling most cards use, and on a tie the first in ordinal order', () => {
    expect(
      countTags([tagged('A-1', 'Mobile'), tagged('A-2', 'mobile'), tagged('A-3', 'mobile')]),
    ).toEqual([{ name: 'mobile', count: 3 }]);
    // Ordinal: every capital sorts before every small letter, which localeCompare would not do.
    expect(countTags([tagged('A-1', 'b'), tagged('A-2', 'B')])).toEqual([{ name: 'B', count: 2 }]);
  });

  it('orders by count, then by name ignoring case', () => {
    expect(
      countTags([tagged('A-1', 'zeta', 'Alpha'), tagged('A-2', 'zeta'), tagged('A-3', 'beta')]),
    ).toEqual([
      { name: 'zeta', count: 2 },
      { name: 'Alpha', count: 1 },
      { name: 'beta', count: 1 },
    ]);
  });
});

import { describe, expect, it } from 'vitest';
import { spokenKeyIn } from './spokenKeyIn';

describe('a spoken key in a note', () => {
  it.each([
    ['ship 906 needs a smaller model', 'SHIP-906'],
    ['Ship 906, needs a smaller model.', 'SHIP-906'],
    ['ship nine oh six needs a smaller model', 'SHIP-906'],
    ['ship nine hundred and six was slow', 'SHIP-906'],
    ['we spoke about ship nine oh one.', 'SHIP-901'],
    ['we lost two days on ship 906', 'SHIP-906'],
    ['the review of ship ten ninety one took long', 'SHIP-1091'],
    ["the ship 906's tests were flaky", 'SHIP-906'],
    ['It was slow. Ship 906 needs a cache', 'SHIP-906'],
    ['we broke SHIP906 twice', 'SHIP-906'],
    ['we broke ship dash nine zero six', 'SHIP-906'],
    ['story ship 12 had no tests', 'SHIP-12'],
    ['bug ship thirteen came back', 'SHIP-13'],
    ['we ship 3 times a week, but item ship 906 was late', 'SHIP-906'],
  ])('reads %j as an item', (note, key) => {
    expect(spokenKeyIn(note, 'SHIP')).toBe(key);
  });

  it.each([
    'we ship 3 times a week',
    'We ship 500 emails a day',
    'we need to ship 100 percent of the tests',
    'the team wants to ship 906 before Friday',
    'Ship 3 times a week',
    'ship 2 features a sprint',
    'Ship 100 percent of the changes behind a flag',
    'ship 100% of them',
    'ship 500 times',
    'ship 100 a day',
    'ship 100 per week',
    'ship 100-200 small changes',
    'ship one hundred times',
    'on ship 3 we disagreed',
    'ship 12 needs tests',
    'ship 906 2 days late',
    'ship 906 2 tests failed',
    'ship nine oh six one test failed',
    'we talked about ship, 906 was the count',
    'ship nine oh six oh and it broke',
    'ship nine oh one of the tests failed',
    'the last ship, 906 rows were lost',
    'ship version 3 took long',
    'the build took 906 seconds',
    'notship 906 was slow',
    'ship nine to done',
  ])('asks about %j', (note) => {
    expect(spokenKeyIn(note, 'SHIP')).toBeNull();
  });
});

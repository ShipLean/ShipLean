import { expect, test } from 'vitest';
import cases from '../../../../../ShipLean.TestSupport/DtoFixtures/design/mockup-pairing-cases.json';
import { pairsLightDark } from './pairsLightDark';

test('pairsLightDark_WhenGivenTheSharedCases_ShouldAgreeWithEveryOne', () => {
  expect(cases.length).toBeGreaterThan(0);
  for (const { name, names, screens } of cases) {
    const expected = screens.some((s) => s.light !== null && s.dark !== null);
    expect([name, pairsLightDark(names.map((n) => ({ name: n, type: '' })))]).toEqual([
      name,
      expected,
    ]);
  }
});

test('pairsLightDark_WhenTwoPagesDifferByThemeWord_ShouldNotPair', () => {
  expect(
    pairsLightDark([
      { name: 'a-light.html', type: 'text/html' },
      { name: 'a-dark.html', type: 'text/html' },
    ]),
  ).toBe(false);
});

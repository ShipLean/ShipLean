import { expect, test } from 'vitest';
import cases from '../../../ShipLean.TestSupport/DtoFixtures/design/mockup-file-cases.json';
import { canMarkAsMockup } from './mockupFiles';

test('canMarkAsMockup_WhenGivenTheSharedCases_ShouldPassEveryOne', () => {
  expect(cases.length).toBeGreaterThan(0);
  for (const { name, contentType, canMark } of cases) {
    expect([name, contentType, canMarkAsMockup(name, contentType)]).toEqual([
      name,
      contentType,
      canMark,
    ]);
  }
});

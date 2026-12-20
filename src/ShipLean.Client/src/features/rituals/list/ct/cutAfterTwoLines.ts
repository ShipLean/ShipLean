import { expect } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { ritualFixtures } from '../../fixtures';
import { ritualsTestIds as ids } from '../../testIds';

/**
 * Checks the last run of the second row (its text is {@link listWithLongRunText}'s 2,000 characters): the text is cut after two
 * lines, and the time after it is a part of its own that stays whole, inside the cell.
 */
export const expectLastRunCutAfterTwoLines = async (page: Page) => {
  const cell = page.getByTestId(ids.row).nth(1).getByTestId(ids.rowLastRun);
  const parts = await cell.evaluate((td) => {
    const text = td.firstElementChild!.lastElementChild!;
    const cut = text.firstElementChild!;
    const time = text.lastElementChild!;
    const lineHeight = parseFloat(getComputedStyle(cut).lineHeight);
    const timeBox = time.getBoundingClientRect();
    return {
      lines: cut.getBoundingClientRect().height / lineHeight,
      cell: td.getBoundingClientRect().height / lineHeight,
      time: time.textContent,
      timeInside: timeBox.right <= td.getBoundingClientRect().right && timeBox.width > 20,
    };
  });
  expect(parts.lines).toBeGreaterThan(1.5);
  expect(parts.lines).toBeLessThanOrEqual(2.05);
  expect(parts.cell).toBeLessThan(3);
  expect(parts.time).toBe(ritualFixtures.list.rituals[1].lastRun!.atLabel);
  expect(parts.timeInside).toBe(true);
};

import { expect } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { ritualFixtures } from '../../fixtures';
import { ritualsTestIds as ids } from '../../testIds';

/**
 * Checks the last run of the second row (its text is {@link listWithLongRunText}'s 2,000 characters): the text is cut after two
 * lines, and the time after it is a part of its own that stays whole inside the cell, on the text's last line or under the text.
 */
export const expectLastRunCutAfterTwoLines = async (page: Page) => {
  const cell = page.getByTestId(ids.row).nth(1).getByTestId(ids.rowLastRun);
  const parts = await cell.evaluate((td) => {
    const text = td.firstElementChild!.lastElementChild!;
    const cut = text.firstElementChild!;
    const time = text.lastElementChild!;
    const style = getComputedStyle(td);
    const lineHeight = parseFloat(getComputedStyle(cut).lineHeight);
    const timeBox = time.getBoundingClientRect();
    const cellBox = td.getBoundingClientRect();
    const content =
      cellBox.height -
      parseFloat(style.paddingTop) -
      parseFloat(style.paddingBottom) -
      parseFloat(style.borderBottomWidth);
    return {
      lines: cut.getBoundingClientRect().height / lineHeight,
      reallyCut: cut.scrollHeight > cut.clientHeight,
      content: content / lineHeight,
      time: time.textContent,
      timeVisible: getComputedStyle(time).visibility === 'visible' && timeBox.width > 20,
      timeInside:
        timeBox.left >= cellBox.left &&
        timeBox.right <= cellBox.right &&
        timeBox.top >= cellBox.top &&
        timeBox.bottom <= cellBox.bottom,
    };
  });
  // The text: at most two lines high, and really cut.
  expect(parts.lines).toBeGreaterThan(1.5);
  expect(parts.lines).toBeLessThanOrEqual(2.05);
  expect(parts.reallyCut).toBe(true);
  // The time: whole, visible and inside the cell.
  expect(parts.time).toBe(ritualFixtures.list.rituals[1].lastRun!.atLabel);
  expect(parts.timeVisible).toBe(true);
  expect(parts.timeInside).toBe(true);
  // The cell: the two lines of the text and one line for the time, and no more.
  expect(parts.content).toBeLessThanOrEqual(3.1);
};

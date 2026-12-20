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
  const cutText = await cell.getByTestId(ids.rowLastRunText).evaluate((cut) => {
    const lineHeight = parseFloat(getComputedStyle(cut).lineHeight);
    return {
      lines: cut.getBoundingClientRect().height / lineHeight,
      reallyCut: cut.scrollHeight > cut.clientHeight,
      lineHeight,
    };
  });
  const time = cell.getByTestId(ids.rowLastRunTime);
  const timeBox = (await time.boundingBox())!;
  const timeVisible = await time.evaluate(
    (element) => getComputedStyle(element).visibility === 'visible',
  );
  const cellBox = (await cell.boundingBox())!;
  const style = await cell.evaluate((td) => {
    const computed = getComputedStyle(td);
    return {
      padding: parseFloat(computed.paddingTop) + parseFloat(computed.paddingBottom),
      border: parseFloat(computed.borderBottomWidth),
    };
  });
  const parts = {
    lines: cutText.lines,
    reallyCut: cutText.reallyCut,
    content: (cellBox.height - style.padding - style.border) / cutText.lineHeight,
    time: await time.textContent(),
    timeVisible: timeVisible && timeBox.width > 20,
    timeInside:
      timeBox.x >= cellBox.x &&
      timeBox.x + timeBox.width <= cellBox.x + cellBox.width &&
      timeBox.y >= cellBox.y &&
      timeBox.y + timeBox.height <= cellBox.y + cellBox.height,
  };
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

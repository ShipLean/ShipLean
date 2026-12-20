import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals } from '../ct/stubRituals';
import { ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';

// What a person sees on one ritual's page at 1280 px (design/screens/ritual.light.png, the design's `.sel > td`, `.open > td` and
// `.panel > header`): the open run's row and the area under it are one tint with no line between them, a line follows the
// area, and the heads of the cards "Runs" and "Prompt" are 36 px tall.
const ritual = ritualFixtures.ritual;
const [open] = ritualFixtures.runs.runs;

const mount = async (page: Page) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await stubShell(page);
  await stubRituals(page, { ritual });
};

const styleOf = (page: Page, testId: string, ancestor: 'tr' | 'td') =>
  page
    .getByTestId(testId)
    .locator(`xpath=ancestor::${ancestor}[1]`)
    .evaluate((element) => {
      const style = getComputedStyle(element);
      return {
        background: style.backgroundColor,
        borderBottom: style.borderBottomWidth,
      };
    });

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualPage_WhenARunIsOpen_ShouldTintTheAreaUnderItsRowLikeTheRowAndEndItWithALine_${scheme}`, async ({
    mount: mountComponent,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await mount(page);
    await mountComponent(<AppRoutes />, {
      hooksConfig: { route: `/p/SHIP/rituals/${ritual.id}?run=${open.id}` },
    });

    await expect(page.getByTestId(ids.runPanel)).toBeVisible();
    const row = page.getByTestId(ids.runRow).first();
    const rowStyle = await row.evaluate((element) => {
      const cell = element.firstElementChild!;
      const style = getComputedStyle(cell);
      return { background: getComputedStyle(element).backgroundColor, cell: style.backgroundColor };
    });
    const area = await styleOf(page, ids.runPanel, 'td');
    // The tint is on the row and, under the card, on the area: the same colour, and not transparent.
    expect(rowStyle.background).not.toBe('rgba(0, 0, 0, 0)');
    expect(area.background).toBe(rowStyle.background);
    // No line between the row and the area, a line under the area (the next run follows).
    const rowLine = await row.evaluate((element) => getComputedStyle(element).borderBottomWidth);
    expect(rowLine).toBe('0px');
    expect(area.borderBottom).toBe('1px');
  });
}

test('RitualPage_AtDesktopWidth_ShouldGiveTheCardsOfRunsAndPromptA36PxHead', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<AppRoutes />, { hooksConfig: { route: `/p/SHIP/rituals/${ritual.id}` } });

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  const head = async (title: string) =>
    (await page
      .getByRole('heading', { name: title, exact: true })
      .locator('xpath=..')
      .boundingBox())!.height;
  expect(await head('Runs')).toBe(36);
  expect(await head('Prompt')).toBe(36);
});

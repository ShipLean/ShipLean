import { expect, test } from '@playwright/experimental-ct-react';
import { LONG_RITUAL_NAME } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { RitualsHeader } from './RitualsHeader';

// The bar of every Rituals screen on a phone (390 px; design/screens/rituals-phone.light.png, ritual-phone.light.png), in light
// and dark: no subtitle; a button that fits stays on the title's line at the right end; buttons that don't fit go under the
// title at the left; nothing scrolls sideways. The 1280 px version is RitualsHeader.spec.tsx.
for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsHeader_WhenTitleAndButtonFit_ShouldShareALineWithoutTheSubtitle_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await mount(
      <RitualsHeader
        title="Rituals"
        subtitle="Prompts an agent runs on a schedule"
        actions={
          <button type="button" data-testid="new" className="btn">
            New ritual
          </button>
        }
      />,
    );

    await expect(page.getByTestId(ids.pageSubtitle)).toBeHidden();
    const title = (await page.getByTestId(ids.pageTitle).boundingBox())!;
    const add = (await page.getByTestId('new').boundingBox())!;
    expect(Math.abs(add.y + add.height / 2 - (title.y + title.height / 2))).toBeLessThan(4);
    expect(add.x + add.width).toBe(390 - 12);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });

  test(`RitualsHeader_WhenButtonsDoNotFit_ShouldPutThemUnderTheTitleAtTheLeft_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await mount(
      <RitualsHeader
        title={LONG_RITUAL_NAME}
        beside={<span data-testid="beside">On</span>}
        actions={
          <>
            <button type="button" data-testid="run-now" className="btn">
              Run now
            </button>
            <button type="button" data-testid="edit" className="btn">
              Edit
            </button>
          </>
        }
      />,
    );

    await expect(page.getByTestId(ids.pageTitle)).toHaveText(LONG_RITUAL_NAME);
    await expect(page.getByTestId('beside')).toBeVisible();
    const title = (await page.getByTestId(ids.pageTitle).boundingBox())!;
    const runNow = (await page.getByTestId('run-now').boundingBox())!;
    const edit = (await page.getByTestId('edit').boundingBox())!;
    // The long name needs several lines at 390 px, and the buttons sit under it with their left edge on its left edge.
    expect(title.height).toBeGreaterThan(40);
    expect(runNow.y).toBeGreaterThanOrEqual(title.y + title.height);
    expect(runNow.x).toBe(title.x);
    expect(edit.y).toBe(runNow.y);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}

// The mock-up's phone rules (design/ship-2676-rituals.html, `.head{padding:10px 12px}` and its 10 px gaps): the bar pads 10 px
// above and below and 12 px at the sides, its title has a 1.25 line, and the groups sit 10 px apart.
test('RitualsHeader_OnAPhone_ShouldPadTenByTwelveWithTenPixelGapsAndATitleLineOfOnePointTwoFive', async ({
  mount,
  page,
}) => {
  await mount(
    <RitualsHeader
      title={LONG_RITUAL_NAME}
      beside={<span data-testid="beside">On</span>}
      actions={
        <>
          <button type="button" data-testid="run-now" className="btn">
            Run now
          </button>
          <button type="button" data-testid="edit" className="btn">
            Edit
          </button>
        </>
      }
    />,
  );

  const bar = await page.getByTestId(ids.header).evaluate((element) => {
    const style = getComputedStyle(element);
    return {
      top: style.paddingTop,
      bottom: style.paddingBottom,
      left: style.paddingLeft,
      right: style.paddingRight,
      rowGap: style.rowGap,
    };
  });
  expect(bar).toEqual({ top: '10px', bottom: '10px', left: '12px', right: '12px', rowGap: '10px' });
  const title = (await page.getByTestId(ids.pageTitle).boundingBox())!;
  const runNow = (await page.getByTestId('run-now').boundingBox())!;
  const edit = (await page.getByTestId('edit').boundingBox())!;
  expect(runNow.y - (title.y + title.height)).toBe(10);
  expect(edit.x - (runNow.x + runNow.width)).toBe(10);
  await expect(page.getByTestId(ids.pageTitle)).toHaveCSS('line-height', '22.5px');
});

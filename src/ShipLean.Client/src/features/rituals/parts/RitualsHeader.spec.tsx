import { expect, test } from '@playwright/experimental-ct-react';
import { LONG_RITUAL_NAME } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { RitualsHeader } from './RitualsHeader';

// The bar of every Rituals screen at 1280 px (design/screens/rituals.light.png, ritual.light.png), in light and dark: the
// buttons stay on the title's line at the right end, and a long title wraps beside them. The phone is
// RitualsHeader.phone.spec.tsx.
const veryLongTitle = `${LONG_RITUAL_NAME}. ${LONG_RITUAL_NAME}`;

// A mount is 248px narrower than the window (docs/testing.md, "Component mounts").
const BAR_WIDTH = 1280 - 248;

const buttons = (
  <>
    <button type="button" data-testid="run-now" className="btn">
      Run now
    </button>
    <button type="button" data-testid="edit" className="btn">
      Edit
    </button>
  </>
);

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsHeader_WhenTitleIsLong_ShouldWrapBesideTheButtonsAtTheRightEnd_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(
      <RitualsHeader
        title={veryLongTitle}
        subtitle="Prompts an agent runs on a schedule"
        beside={<span data-testid="beside">On</span>}
        actions={buttons}
      />,
    );

    await expect(page.getByTestId(ids.pageTitle)).toHaveText(veryLongTitle);
    await expect(page.getByTestId(ids.pageSubtitle)).toBeVisible();
    await expect(page.getByTestId('beside')).toBeVisible();
    const title = (await page.getByTestId(ids.pageTitle).boundingBox())!;
    const edit = (await page.getByTestId('edit').boundingBox())!;
    const runNow = (await page.getByTestId('run-now').boundingBox())!;
    // The title wraps onto more than one line, and the buttons stay on its first line at the right end of the bar.
    expect(title.height).toBeGreaterThan(30);
    expect(runNow.y).toBeLessThan(title.y + 26);
    expect(edit.y).toBeLessThan(title.y + 26);
    expect(edit.x + edit.width).toBe(BAR_WIDTH - 16);
    const bar = (await page.locator('header').boundingBox())!;
    expect(bar.x).toBe(0);
    expect(bar.width).toBe(BAR_WIDTH);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });

  test(`RitualsHeader_WhenTitleIsShort_ShouldShowTheSubtitleAndTheButtonOnOneLine_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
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

    const title = (await page.getByTestId(ids.pageTitle).boundingBox())!;
    const subtitle = (await page.getByTestId(ids.pageSubtitle).boundingBox())!;
    const add = (await page.getByTestId('new').boundingBox())!;
    expect(subtitle.x).toBeGreaterThan(title.x + title.width);
    expect(add.x + add.width).toBe(BAR_WIDTH - 16);
    expect(Math.abs(add.y + add.height / 2 - (title.y + title.height / 2))).toBeLessThan(4);
  });
}

test('RitualsHeader_WhenOnlyATitle_ShouldShowNoSubtitleOrButtons', async ({ mount, page }) => {
  await mount(<RitualsHeader title="New ritual" />);

  await expect(page.getByTestId(ids.pageTitle)).toHaveText('New ritual');
  await expect(page.getByTestId(ids.pageSubtitle)).toHaveCount(0);
});

test('RitualsHeader_WhenTheTitleIsOneLineWithAButton_ShouldBe51PxTallLikeTheMockUp', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await mount(<RitualsHeader title="Rituals" actions={buttons} />);

  // 11 px above and below the 28 px button, and the 1 px border: the border sits at 88 to 89 under the 38 px top bar.
  const bar = (await page.getByTestId(ids.header).boundingBox())!;
  expect(bar.height).toBe(51);
});

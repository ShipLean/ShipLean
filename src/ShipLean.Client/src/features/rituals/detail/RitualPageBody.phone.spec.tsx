import { expect, test } from '@playwright/experimental-ct-react';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals } from '../ct/stubRituals';
import { LONG_PROMPT_LINE, LONG_RITUAL_NAME, ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { RitualPageBodyHarness } from './ct/RitualPageBodyHarness';

// One ritual on a phone (390 px, design/screens/ritual-phone.light.png): the buttons drop under a title that wraps, the runs, the
// prompt and the rail follow one under another, and nothing scrolls sideways. The 1280 px version is RitualPageBody.spec.tsx.
const ritual = ritualFixtures.ritual;

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualPageBody_At390px_ShouldStackTheBarRunsPromptAndRailWithoutScrollingSideways_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await stubShell(page);
    await stubRituals(page, {
      ritual: {
        ...ritual,
        name: `${LONG_RITUAL_NAME}. ${LONG_RITUAL_NAME}`,
        prompt: `${LONG_PROMPT_LINE.replaceAll(' ', '_')}\nsecond line`,
      },
    });
    await mount(<RitualPageBodyHarness ritualId={ritual.id} />);
    await expect(page.getByTestId(ids.runRow)).toHaveCount(4);

    const box = async (id: string) => (await page.getByTestId(id).boundingBox())!;
    const title = await box(ids.pageTitle);
    const runNow = await box(ids.runNow);
    const edit = await box(ids.edit);
    const runs = await box(ids.runs);
    const prompt = await box(ids.prompt);
    const rail = await box(ids.railSchedule);
    // The title wraps and the buttons sit under it at the left.
    expect(title.height).toBeGreaterThan(60);
    expect(runNow.y).toBeGreaterThanOrEqual(title.y + title.height);
    expect(edit.y).toBeGreaterThanOrEqual(title.y + title.height);
    expect(runNow.x).toBeLessThan(40);
    // 12 px between the bar and the first card, and at each side (design/screens/ritual-phone.light.png).
    const bar = (await page.getByTestId(ids.header).boundingBox())!;
    expect(runs.y - (bar.y + bar.height)).toBe(12);
    expect(runs.x).toBe(12);
    expect(390 - (runs.x + runs.width)).toBe(12);
    // Runs, then prompt, then the rail.
    expect(prompt.y).toBeGreaterThan(runs.y + runs.height);
    expect(rail.y).toBeGreaterThan(prompt.y + prompt.height);
    // The 400-character line wraps inside its box.
    expect(prompt.x + prompt.width).toBeLessThanOrEqual(390);
    expect(
      await page
        .getByTestId(ids.prompt)
        .evaluate((element) => element.scrollWidth - element.clientWidth),
    ).toBeLessThanOrEqual(0);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}

test('RitualPageBody_At390pxWhenRunNowIsRefused_ShouldShowTheMessageUnderTheButtonsInsideTheScreen', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubRituals(
    page,
    { ritual },
    {
      runNow: {
        status: 409,
        json: { error: 'This ritual is already running.', code: 'conflict' },
      },
    },
  );
  await mount(<RitualPageBodyHarness ritualId={ritual.id} />);

  await page.getByTestId(ids.runNow).click();
  const message = page.getByTestId(ids.runNowError);
  await expect(message).toHaveText('This ritual is already running.');
  const runNow = (await page.getByTestId(ids.runNow).boundingBox())!;
  const text = (await message.boundingBox())!;
  expect(text.y).toBeGreaterThanOrEqual(runNow.y + runNow.height);
  expect(text.x + text.width).toBeLessThanOrEqual(390);
});

// The mock-up's phone rules: the cards are 14 px apart, the buttons 10 px, and the rail pads 16 px.
test('RitualPageBody_OnAPhone_ShouldKeepTheCardsFourteenApartTheButtonsTenAndTheRailPaddedSixteen', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubRituals(page);
  await mount(<RitualPageBodyHarness ritualId={ritual.id} />);
  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);

  const runs = (await page.getByTestId(ids.runs).boundingBox())!;
  const prompt = (await page.getByTestId(ids.prompt).locator('..').boundingBox())!;
  expect(prompt.y - (runs.y + runs.height)).toBe(14);
  const runNow = (await page.getByTestId(ids.runNow).boundingBox())!;
  const edit = (await page.getByTestId(ids.edit).boundingBox())!;
  expect(edit.x - (runNow.x + runNow.width)).toBe(10);
  await expect(page.getByTestId(ids.rail)).toHaveCSS('padding-left', '16px');
  await expect(page.getByTestId(ids.rail)).toHaveCSS('padding-right', '16px');
});

import { expect, test } from '@playwright/experimental-ct-react';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals } from '../ct/stubRituals';
import { LONG_RITUAL_NAME, ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { RitualFormHarness } from './ct/RitualFormHarness';

// The form on a phone (390 px; there is no phone picture): the rail goes under the form, the buttons stay in the header and
// nothing scrolls sideways, in light and dark. The 1280 px version is RitualForm.spec.tsx.
const saved = ritualFixtures.form.ritual!;

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualForm_At390px_ShouldPutTheRailUnderTheFormAndNothingScrollsSideways_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await stubShell(page);
    await stubRituals(page, {
      form: { ...ritualFixtures.form, ritual: { ...saved, name: LONG_RITUAL_NAME } },
    });
    await mount(<RitualFormHarness ritualId={saved.id} />, {
      hooksConfig: { route: `/p/SHIP/rituals/${saved.id}/edit` },
    });
    await expect(page.getByTestId(ids.previewNextRun)).toHaveCount(5);

    const connection = (await page.getByTestId(ids.formConnection).boundingBox())!;
    const rail = (await page.getByTestId(ids.railSchedule).boundingBox())!;
    expect(rail.y).toBeGreaterThan(connection.y + connection.height);
    const header = (await page.locator('header').boundingBox())!;
    expect(header.x).toBe(0);
    expect(header.width).toBe(390);
    const save = (await page.getByTestId(ids.formSave).boundingBox())!;
    expect(save.x + save.width).toBeLessThanOrEqual(390 - 12);
    const name = (await page.getByTestId(ids.formName).boundingBox())!;
    expect(name.x).toBeGreaterThanOrEqual(12);
    expect(name.x + name.width).toBeLessThanOrEqual(390 - 12);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
    await page.screenshot({
      fullPage: true,
      path: `${process.env.RITUAL_SHOTS ?? 'test-results'}/ritual-form-phone-${scheme}.png`,
    });
  });
}

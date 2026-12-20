import { expect, test } from '@playwright/experimental-ct-react';
import { ritualsTestIds as ids } from '../testIds';
import { harnessIds } from '../parts/ct/harnessIds';
import { RitualsStatesHarness } from '../parts/ct/RitualsStatesHarness';

// The page of a project with no rituals at 1000 px (design/screens/rituals-empty.light.png), in light and dark. The phone is
// RitualsEmpty.phone.spec.tsx.
const starters = [
  ['dependencyCheck', 'Dependency check', 'Weekdays at 02:00.'],
  ['stalePullRequests', 'Stale pull request sweep', 'Mondays at 09:00.'],
  ['backlogTidy', 'Backlog tidy', 'Mondays at 08:00.'],
];

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsEmpty_WhenAdmin_ShouldShowTheThreeStartersAndNewRitual_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1000, height: 700 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(<RitualsStatesHarness which="empty" canManage />, {
      hooksConfig: { route: '/p/SHIP/rituals' },
    });

    await expect(page.getByTestId(ids.empty)).toContainText('No rituals yet');
    await expect(page.getByTestId(ids.starter)).toHaveCount(3);
    for (const [index, [id, name, when]] of starters.entries()) {
      const starter = page.getByTestId(ids.starter).nth(index);
      await expect(starter).toHaveAttribute('data-starter', id);
      await expect(starter).toContainText(name);
      await expect(starter).toContainText(when);
    }
    await expect(page.getByTestId(ids.newRitual)).toHaveText('New ritual');
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}

test('RitualsEmpty_WhenAStarterIsChosen_ShouldOpenTheFormWithTheStarterInTheAddress', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1000, height: 700 });
  await mount(<RitualsStatesHarness which="empty" canManage />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  await page.getByTestId(ids.starter).nth(1).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText(
    '/p/SHIP/rituals/new?starter=stalePullRequests',
  );
});

test('RitualsEmpty_WhenNewRitualIsChosen_ShouldOpenTheFormWithoutAStarter', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1000, height: 700 });
  await mount(<RitualsStatesHarness which="empty" canManage />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  await page.getByTestId(ids.newRitual).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText('/p/SHIP/rituals/new');
});

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsEmpty_WhenMember_ShouldSayThereAreNoRitualsWithoutStarters_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1000, height: 700 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(<RitualsStatesHarness which="empty" canManage={false} />, {
      hooksConfig: { route: '/p/SHIP/rituals' },
    });

    await expect(page.getByTestId(ids.empty)).toContainText('No rituals yet');
    await expect(page.getByTestId(ids.starter)).toHaveCount(0);
    await expect(page.getByTestId(ids.newRitual)).toHaveCount(0);
  });
}

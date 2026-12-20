import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { RitualListDto } from '@shiplean/core/api/rituals';
import { componentTestIds } from '../../../components/testIds';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { stubRituals, type RitualWrites } from '../ct/stubRituals';
import { ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { harnessIds } from './ct/harnessIds';
import { RitualSwitchHarness } from './ct/RitualSwitchHarness';

// The switch in a row of the list and in the page's bar (design/screens/rituals.light.png, ritual.light.png) at 1280 px.
const row = ritualFixtures.list.rituals[0];
const enabledUrl = `**/api/projects/p1/rituals/${row.id}/enabled`;

// The list read answers with whatever `state.enabled` holds, so a write that "arrives" can change what the next read says.
const mountWith = async (page: Page, state: { enabled: boolean }, writes: RitualWrites = {}) => {
  await stubShell(page);
  const stubbed = await stubRituals(page, {}, writes);
  await page.route('**/api/projects/p1/rituals', (route) => {
    const list: RitualListDto = {
      ...ritualFixtures.list,
      rituals: ritualFixtures.list.rituals.map((item) =>
        item.id === row.id ? { ...item, enabled: state.enabled } : item,
      ),
    };
    return route.fulfill({ json: list });
  });
  return stubbed;
};

for (const variant of ['row', 'bar'] as const) {
  for (const scheme of ['light', 'dark'] as const) {
    test(`RitualSwitch_WhenAdminClicksIn${variant}_ShouldSendTheChangeAtOnce_${scheme}`, async ({
      mount,
      page,
    }) => {
      await page.emulateMedia({ colorScheme: scheme });
      const state = { enabled: true };
      const { requests } = await mountWith(page, state);
      await mount(<RitualSwitchHarness variant={variant} canManage ritualId={row.id} />, {
        hooksConfig: { route: '/p/SHIP/rituals' },
      });

      const toggle = page.getByTestId(ids.ritualSwitch);
      await expect(toggle).toBeChecked();
      await expect(toggle).toHaveAccessibleName(`Run ${row.name}`);
      state.enabled = false;
      await toggle.click();

      // At once: before the answer, the switch already shows the new value.
      await expect(toggle).not.toBeChecked();
      await expect
        .poll(() => requests.filter((request) => request.method === 'PUT'))
        .toEqual([
          {
            method: 'PUT',
            url: `/api/projects/p1/rituals/${row.id}/enabled`,
            body: { enabled: false },
          },
        ]);
      await expect(toggle).not.toBeChecked();
    });
  }
}

test('RitualSwitch_WhenClickedInARow_ShouldNotOpenTheRow', async ({ mount, page }) => {
  const state = { enabled: true };
  await mountWith(page, state);
  await mount(<RitualSwitchHarness variant="row" canManage ritualId={row.id} />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  state.enabled = false;
  await page.getByTestId(ids.ritualSwitch).click();
  await expect(page.getByTestId(ids.ritualSwitch)).not.toBeChecked();
  await expect(page.getByTestId(harnessIds.rowOpened)).toHaveText('0');
  await page.getByTestId(harnessIds.row).click({ position: { x: 4, y: 4 } });
  await expect(page.getByTestId(harnessIds.rowOpened)).toHaveText('1');
});

test('RitualSwitch_WhenTheSaveFails_ShouldGoBackAndShowTheServersMessage', async ({
  mount,
  page,
}) => {
  const message = 'Only project admins can switch a ritual.';
  await mountWith(
    page,
    { enabled: true },
    { enabled: { status: 403, json: { code: 'forbidden', error: message } } },
  );
  await mount(<RitualSwitchHarness variant="bar" canManage ritualId={row.id} />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  const toggle = page.getByTestId(ids.ritualSwitch);
  await toggle.click();

  await expect(page.getByTestId(componentTestIds.toast)).toHaveText(new RegExp(message));
  await expect(page.getByTestId(componentTestIds.toast)).toHaveAttribute('data-tone', 'danger');
  await expect(toggle).toBeChecked();
});

test('RitualSwitch_WhenAMemberLooksAtIt_ShouldShowTheWordAndNoControl', async ({ mount, page }) => {
  const { requests } = await mountWith(page, { enabled: false });
  await mount(<RitualSwitchHarness variant="row" canManage={false} ritualId={row.id} />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  const shown = page.getByTestId(ids.ritualSwitch);
  await expect(shown).toHaveText(`Run ${row.name}: Off`);
  await expect(shown.locator('input')).toHaveCount(0);
  await shown.click();
  expect(requests.filter((request) => request.method === 'PUT')).toEqual([]);
});

test('RitualSwitch_WhenUsedWithTheKeyboard_ShouldSendTheChange', async ({ mount, page }) => {
  const state = { enabled: true };
  const { requests } = await mountWith(page, state);
  await mount(<RitualSwitchHarness variant="row" canManage ritualId={row.id} />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  const toggle = page.getByTestId(ids.ritualSwitch);
  await toggle.focus();
  await expect(toggle).toBeFocused();
  state.enabled = false;
  await page.keyboard.press('Space');

  await expect(toggle).not.toBeChecked();
  await expect
    .poll(() => requests.filter((request) => request.method === 'PUT').map((r) => r.body))
    .toEqual([{ enabled: false }]);
});

test('RitualSwitch_WhenClickedTwiceWhileSaving_ShouldIgnoreTheSecondClick', async ({
  mount,
  page,
}) => {
  const state = { enabled: true };
  await mountWith(page, state);
  let saves = 0;
  let release: () => void = () => undefined;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  // Registered after the stub, so it answers first: the save stays open until the test lets it go.
  await page.route(enabledUrl, async (route) => {
    saves += 1;
    await gate;
    await route.fulfill({ status: 204 });
  });
  await mount(<RitualSwitchHarness variant="row" canManage ritualId={row.id} />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  const toggle = page.getByTestId(ids.ritualSwitch);
  await toggle.click();
  await expect(toggle).not.toBeChecked();
  await expect(toggle).toHaveAttribute('aria-busy', 'true');
  await toggle.click();
  await expect(toggle).not.toBeChecked();
  state.enabled = false;
  release();

  await expect(toggle).toHaveAttribute('aria-busy', 'false');
  await expect(toggle).not.toBeChecked();
  expect(saves).toBe(1);
});

test('RitualSwitch_WhenSomeoneElseSwitchesItAfterOurSave_ShouldShowTheValueFromItsProps', async ({
  mount,
  page,
}) => {
  const state = { enabled: true };
  await mountWith(page, state);
  await mount(<RitualSwitchHarness variant="bar" canManage ritualId={row.id} />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  const toggle = page.getByTestId(ids.ritualSwitch);
  state.enabled = false;
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-busy', 'false');
  await expect(toggle).not.toBeChecked();

  // A teammate switches it on again: the next read says so, and the switch follows although we last chose off.
  state.enabled = true;
  await page.getByTestId(harnessIds.refetch).click();
  await expect(toggle).toBeChecked();
});

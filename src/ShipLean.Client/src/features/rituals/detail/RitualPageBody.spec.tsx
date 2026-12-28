import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { RitualDto } from '@shiplean/core/api/rituals';
import { AppRoutes } from '../../../AppRoutes';
import { componentTestIds } from '../../../components/testIds';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { pagesTestIds } from '../../pages/testIds';
import { stubRituals, type RitualReads } from '../ct/stubRituals';
import { LONG_PROMPT_LINE, LONG_RITUAL_NAME, ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { harnessIds } from './ct/harnessIds';
import { RitualPageBodyHarness } from './ct/RitualPageBodyHarness';

// One ritual at 1280 px (design/screens/ritual.light.png): the bar with the switch, Run now and Edit, the runs, the prompt and
// the rail. The phone is RitualPageBody.phone.spec.tsx; Run now is RunNow.spec.tsx.
const ritual: RitualDto = ritualFixtures.ritual;

const mount = async (page: Page, reads: RitualReads = {}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await stubShell(page);
  return stubRituals(page, { ritual, ...reads });
};

const sideways = (page: Page) =>
  page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualPageBody_WhenAdmin_ShouldShowTheBarTheRunsThePromptAndTheRail_${scheme}`, async ({
    mount: mountComponent,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await mount(page);
    await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

    await expect(page.getByTestId(ids.pageTitle)).toHaveText(ritual.name);
    await expect(page.getByTestId(ids.ritualSwitch)).toBeChecked();
    await expect(page.getByTestId(ids.pageSubtitle)).toHaveText('On');
    await expect(page.getByTestId(ids.runNow)).toHaveText('Run now');
    await expect(page.getByTestId(ids.edit)).toHaveAttribute(
      'href',
      `/p/SHIP/rituals/${ritual.id}/edit`,
    );
    await expect(page.getByTestId(ids.runs)).toBeVisible();
    await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
    expect(await page.getByTestId(ids.prompt).textContent()).toBe(ritual.prompt);
    await expect(page.getByTestId(ids.railSchedule)).toContainText(ritual.scheduleText);
    await expect(page.getByTestId(ids.railSchedule)).toContainText(ritual.zoneLabel);
    await expect(page.getByTestId(ids.railSchedule)).toContainText(ritual.cron);
    await expect(page.getByTestId(ids.railNextRuns)).toHaveText(
      ritual.nextRuns.map((next) => next.label).join(''),
    );
    await expect(page.getByTestId(ids.railRunsAs)).toContainText(ritual.runsAs.name);
    await expect(page.getByTestId(ids.railRunsAs)).toContainText(
      `Last to save it, ${ritual.runsAs.savedLabel}`,
    );
    await expect(page.getByTestId(ids.railRunsAs)).not.toContainText('no longer');
    const avatar = page.getByTestId(ids.railRunsAs).getByTestId(componentTestIds.avatar);
    await expect(avatar).toHaveText(ritual.runsAs.initials);
    await expect(avatar).toHaveCSS('background-color', 'rgb(47, 127, 216)');
    await expect(page.getByTestId(ids.railConnection)).toContainText(
      'agent-relay (project default)',
    );
    expect(await sideways(page)).toBeLessThanOrEqual(0);
  });
}

test('RitualPageBody_WhenMember_ShouldHideRunNowAndEditAndShowTheWordOn', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, { ritual: { ...ritual, canManage: false } });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await expect(page.getByTestId(ids.pageTitle)).toHaveText(ritual.name);
  await expect(page.getByTestId(ids.ritualSwitch)).toHaveText(`Run ${ritual.name}: On`);
  await expect(page.getByTestId(ids.pageSubtitle)).toHaveCount(0);
  await expect(page.getByTestId(ids.runNow)).toHaveCount(0);
  await expect(page.getByTestId(ids.edit)).toHaveCount(0);
  await expect(page.getByTestId(ids.railRunsAs)).not.toContainText('Saving this ritual');
});

test('RitualPageBody_WhenRitualIsOff_ShouldShowOffAndStillOfferRunNow', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, { ritual: { ...ritual, enabled: false, nextRuns: [] } });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await expect(page.getByTestId(ids.ritualSwitch)).not.toBeChecked();
  await expect(page.getByTestId(ids.pageSubtitle)).toHaveText('Off');
  await expect(page.getByTestId(ids.runNow)).toBeEnabled();
  await expect(page.getByTestId(ids.railNextRuns)).toContainText(
    'No runs are scheduled while it is off.',
  );
});

test('RitualPageBody_WhenItNeverRan_ShouldShowTheEmptyRunsAndTheRail', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, {
    ritual: { ...ritual, runCount: 0, firstRunLabel: null },
    runs: { runs: [], nextBefore: null },
  });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await expect(page.getByTestId(ids.runsEmpty)).toBeVisible();
  await expect(page.getByTestId(ids.runsCount)).toHaveCount(0);
  await expect(page.getByTestId(ids.railNextRuns)).toContainText(ritual.nextRuns[0].label);
  await expect(page.getByTestId(ids.prompt)).toBeVisible();
});

test('RitualPageBody_WhenThePersonHasLeft_ShouldSayItAndTellAnAdminSavingMakesItRunAsThem', async ({
  mount: mountComponent,
  page,
}) => {
  const left = { ...ritual, runsAs: { ...ritual.runsAs, isMember: false } };
  await mount(page, { ritual: left });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  const rail = page.getByTestId(ids.railRunsAs);
  await expect(rail).toContainText(`${ritual.runsAs.name} is no longer a member of this project.`);
  // The person who left still has their avatar.
  await expect(rail.getByTestId(componentTestIds.avatar)).toHaveText(ritual.runsAs.initials);
  await expect(rail).toContainText('Scheduled runs are blocked.');
  await expect(rail).toContainText('Saving this ritual makes it run as you.');
});

test('RitualPageBody_WhenThePersonHasLeftAndViewerIsMember_ShouldNotOfferSaving', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, {
    ritual: { ...ritual, canManage: false, runsAs: { ...ritual.runsAs, isMember: false } },
  });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await expect(page.getByTestId(ids.railRunsAs)).toContainText('is no longer a member');
  await expect(page.getByTestId(ids.railRunsAs)).not.toContainText('Saving this ritual');
});

test('RitualPageBody_WhenPromptHasTwentyThousandCharacters_ShouldShowAllOfItWithItsLineBreaks', async ({
  mount: mountComponent,
  page,
}) => {
  const lines = Array.from(
    { length: 400 },
    (_, i) => `${String(i).padStart(3, '0')} ${'x'.repeat(44)}`,
  ).join('\n');
  const long = `${lines}\n${'z'.repeat(20000 - lines.length - 1)}`;
  expect(long.length).toBe(20000);
  await mount(page, { ritual: { ...ritual, prompt: long } });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  const box = page.getByTestId(ids.prompt);
  expect(await box.textContent()).toBe(long);
  // Every line is on its own line: 400 lines of text, none cut off.
  const rows = await box.evaluate(
    (element) =>
      element.getClientRects()[0].height / parseFloat(getComputedStyle(element).lineHeight),
  );
  expect(Math.round(rows)).toBeGreaterThanOrEqual(401);
  expect(await sideways(page)).toBeLessThanOrEqual(0);
});

test('RitualPageBody_WhenPromptHasOneLineOf400Characters_ShouldWrapItInsideItsBox', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, { ritual: { ...ritual, prompt: `${LONG_PROMPT_LINE.replaceAll(' ', '_')}` } });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  const box = page.getByTestId(ids.prompt);
  const fits = await box.evaluate((element) => ({
    overflow: element.scrollWidth - element.clientWidth,
    rows: element.getClientRects()[0].height / parseFloat(getComputedStyle(element).lineHeight),
  }));
  expect(fits.overflow).toBeLessThanOrEqual(0);
  expect(fits.rows).toBeGreaterThan(2);
  expect(await sideways(page)).toBeLessThanOrEqual(0);
});

test('RitualPageBody_WhenPromptHoldsHtml_ShouldShowItAsText', async ({
  mount: mountComponent,
  page,
}) => {
  const prompt =
    '<b>bold</b>\n<img src="x" onerror="window.pwned = 1">\n<script>window.pwned = 2</script>';
  await mount(page, { ritual: { ...ritual, prompt } });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  const box = page.getByTestId(ids.prompt);
  expect(await box.textContent()).toBe(prompt);
  await expect(box.locator('b, img, script')).toHaveCount(0);
  expect(
    await page.evaluate(() => (window as unknown as { pwned?: number }).pwned),
  ).toBeUndefined();
});

test('RitualPageBody_WhenNameIsLong_ShouldWrapTheTitleBesideTheButtons', async ({
  mount: mountComponent,
  page,
}) => {
  const name = `${LONG_RITUAL_NAME}. ${LONG_RITUAL_NAME}`;
  await mount(page, { ritual: { ...ritual, name } });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await expect(page.getByTestId(ids.pageTitle)).toHaveText(name);
  const title = (await page.getByTestId(ids.pageTitle).boundingBox())!;
  const edit = (await page.getByTestId(ids.edit).boundingBox())!;
  expect(title.height).toBeGreaterThan(30);
  // At the bar's right end: a mount is 248px narrower than the 1280px window, and the bar pads 16px.
  expect(edit.x + edit.width).toBe(1280 - 248 - 16);
  expect(await sideways(page)).toBeLessThanOrEqual(0);
});

test('RitualPageBody_WhileLoading_ShouldShowLoadingAndNothingElse', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let release!: () => void;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route(/\/rituals\/[^/?]+$/, async (route) => {
    await gate;
    await route.fulfill({ json: ritual });
  });
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await expect(page.getByTestId(ids.loading)).toBeVisible();
  await expect(page.getByTestId(ids.pageTitle)).toHaveCount(0);
  await expect(page.getByTestId(ids.runs)).toHaveCount(0);
  release();
  await expect(page.getByTestId(ids.pageTitle)).toHaveText(ritual.name);
  await expect(page.getByTestId(ids.loading)).toHaveCount(0);
});

test('RitualPageBody_WhenTheRequestFails_ShouldShowTheErrorAndReadAgainOnRetry', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let fail = true;
  await page.route(/\/rituals\/[^/?]+$/, (route) =>
    fail
      ? route.fulfill({
          status: 500,
          json: { error: 'Something went wrong.', code: 'internal_error' },
        })
      : route.fulfill({ json: ritual }),
  );
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} />);

  await expect(page.getByTestId(ids.loadError)).toBeVisible();
  await expect(page.getByTestId(ids.pageTitle)).toHaveCount(0);
  fail = false;
  await page.getByTestId(ids.loadRetry).click();
  await expect(page.getByTestId(ids.pageTitle)).toHaveText(ritual.name);
  await expect(page.getByTestId(ids.loadError)).toHaveCount(0);
});

test('RitualPageBody_WhenARefetchFails_ShouldKeepThePageWithItsOpenRun', async ({
  mount: mountComponent,
  page,
}) => {
  const open = ritualFixtures.runs.runs[0].id;
  await mount(page);
  let fail = false;
  await page.route(/\/rituals\/[^/?]+$/, (route) =>
    fail
      ? route.fulfill({
          status: 500,
          json: { error: 'Something went wrong.', code: 'internal_error' },
        })
      : route.fulfill({ json: ritual }),
  );
  await mountComponent(<RitualPageBodyHarness ritualId={ritual.id} initialRunId={open} />);
  const panel = page.getByTestId(ids.runPanel);
  await expect(panel).toHaveAttribute('data-run-id', open);
  await panel.evaluate((element) => {
    (element as unknown as { mark: string }).mark = 'same node';
  });

  fail = true;
  const answered = page.waitForResponse((response) => response.status() === 500);
  await page.getByTestId(harnessIds.reread).dispatchEvent('click');
  await answered;

  await expect(page.getByTestId(ids.loadError)).toHaveCount(0);
  await expect(page.getByTestId(ids.pageTitle)).toHaveText(ritual.name);
  await expect(panel).toHaveAttribute('data-run-id', open);
  expect(await panel.evaluate((element) => (element as unknown as { mark?: string }).mark)).toBe(
    'same node',
  );
  expect(await page.getByTestId(ids.prompt).textContent()).toBe(ritual.prompt);
});

test('RitualPage_WhenTheRitualDoesNotExist_ShouldShowNotFoundInsteadOfTheBody', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await page.route(/\/rituals\/[^/?]+$/, (route) =>
    route.fulfill({ status: 404, json: { error: 'Ritual not found.', code: 'not_found' } }),
  );
  await mountComponent(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/rituals/${ritual.id}` },
  });

  await expect(page.getByTestId(pagesTestIds.notFound)).toBeVisible();
  await expect(page.getByTestId(ids.pageBody)).toHaveCount(0);
});

test('RitualPage_AtDesktopWidth_ShouldRunTheRailToTheBottomOfTheWindow', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/rituals/${ritual.id}` },
  });

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  const rail = (await page.getByTestId(ids.rail).boundingBox())!;
  expect(rail.y + rail.height).toBeGreaterThanOrEqual(900 - 1);
});

test('RitualPage_AtDesktopWidth_ShouldDrawTheRailLikeTheFormsWithNoBackgroundOfItsOwn', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/rituals/${ritual.id}` },
  });

  await expect(page.getByTestId(ids.runRow)).toHaveCount(4);
  const rail = page.getByTestId(ids.rail);
  expect((await rail.boundingBox())!.width).toBe(268);
  expect(await rail.evaluate((element) => getComputedStyle(element).backgroundColor)).toBe(
    'rgba(0, 0, 0, 0)',
  );
  // The text is --text-sm and the small heads --text-2xs.
  const sizes = await page.evaluate(() => {
    const size = (token: string) => {
      const probe = document.createElement('span');
      probe.style.fontSize = `var(${token})`;
      document.body.append(probe);
      const px = parseFloat(getComputedStyle(probe).fontSize);
      probe.remove();
      return px;
    };
    return { sm: size('--text-sm'), xxs: size('--text-2xs') };
  });
  const fontSize = (testId: string, selector: string) =>
    page
      .getByTestId(testId)
      .locator(selector)
      .first()
      .evaluate((element) => parseFloat(getComputedStyle(element).fontSize));
  expect(await fontSize(ids.railSchedule, 'p')).toBe(sizes.sm);
  expect(await fontSize(ids.railConnection, 'p')).toBe(sizes.sm);
  expect(await fontSize(ids.railRunsAs, 'p')).toBe(sizes.sm);
  expect(await fontSize(ids.railSchedule, 'h2')).toBe(sizes.xxs);
  // The runs table gets the room.
  expect((await page.getByTestId(ids.runs).boundingBox())!.width).toBeGreaterThan(900 - 268);
});

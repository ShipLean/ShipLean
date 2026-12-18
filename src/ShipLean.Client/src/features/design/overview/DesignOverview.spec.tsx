import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { DesignSystemDto } from '@shiplean/core/api/design';
import { designSystemOk } from '../ct/designSystemFixture';
import { designTestIds as ids } from '../testIds';
import { OverviewHarness } from './overviewHarness';

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

const system = designSystemOk.system;
if (system === null) throw new Error('the fixture has a system');
const [ds1, ds2, ...rest] = system.tiers;
const withTiers = (tiers: typeof system.tiers, extra = {}): DesignSystemDto => ({
  ...designSystemOk,
  system: { ...system, tiers, ...extra },
});
const withChecks = (checks: typeof ds2.checks) => withTiers([ds1, { ...ds2, checks }, ...rest]);

// The clipboard of the page, recorded instead of written.
async function recordClipboard(page: Page) {
  await page.evaluate(() => {
    const copied: string[] = [];
    (window as unknown as { copied: string[] }).copied = copied;
    Object.defineProperty(navigator, 'clipboard', {
      value: { writeText: (text: string) => Promise.resolve(void copied.push(text)) },
      configurable: true,
    });
  });
}
const copied = (page: Page) =>
  page.evaluate(() => (window as unknown as { copied: string[] }).copied);

test('Overview_WhenNoTierChosen_ShouldShowTheFirstTierThatIsNotComplete', async ({
  mount,
  page,
}) => {
  await mount(<OverviewHarness design={designSystemOk} />);

  await expect(page.getByTestId(ids.headline)).toHaveText('DS1 Tokens');
  await expect(page.getByTestId(ids.overviewBody)).toContainText(
    '1 check fails and 1 isn’t reported before it reaches DS2.',
  );
  const pressed = page.getByTestId(ids.tierButton).and(page.locator('[aria-pressed=true]'));
  await expect(pressed).toHaveAttribute('data-tier', 'DS2');
  await expect(page.getByTestId(ids.checkRow)).toHaveCount(4);
  await expect(page.getByTestId(ids.tierButton).first()).toContainText('9/9');
});

test('Overview_WhenATierIsChosen_ShouldShowItsChecks', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);

  await page.getByTestId(ids.tierButton).filter({ hasText: 'DS4' }).click();

  const rows = page.getByTestId(ids.checkRow);
  await expect(rows).toHaveCount(6);
  await expect(rows.first()).toContainText('4.1');
  await expect(page.getByTestId(ids.tierButton).filter({ hasText: 'DS4' })).toHaveAttribute(
    'aria-pressed',
    'true',
  );
  await expect(page.getByTestId(ids.tierButton).filter({ hasText: 'DS2' })).toHaveAttribute(
    'aria-pressed',
    'false',
  );
});

test('Overview_WhenChecksHaveEveryResult_ShouldGiveEachItsWord', async ({ mount, page }) => {
  const checks = ds2.checks;
  await mount(
    <OverviewHarness
      design={withChecks([
        checks[0],
        checks[1],
        checks[3],
        { ...checks[2], state: 'notReported', fixPrompt: null },
      ])}
    />,
  );

  const results = page.getByTestId(ids.checkResult);
  await expect(results).toHaveText([/Pass$/, /Fail$/, /Claimed$/, /Not reported$/]);
  for (const [index, state] of ['pass', 'fail', 'claimed', 'notReported'].entries())
    await expect(results.nth(index)).toHaveAttribute('data-state', state);
  await expect(page.getByTestId(ids.copyFix)).toHaveCount(1);
  await expect(page.getByTestId(ids.addToBacklog)).toHaveCount(1);
});

test('Overview_WhenCopyFixPromptIsClicked_ShouldCopyThePromptAndSayIt', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);
  await recordClipboard(page);

  await page.getByTestId(ids.copyFix).click();

  expect(await copied(page)).toEqual(['Fix check 2.2 (Current screens).']);
  await expect(page.getByRole('region', { name: 'Notifications' })).toContainText('copied');
});

test('Overview_WhenTryPromptIsCopied_ShouldCopyIt', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);
  await recordClipboard(page);

  await page.getByTestId(ids.copyTryPrompt).click();

  expect(await copied(page)).toEqual([system.tryPrompt]);
  await expect(page.getByTestId(ids.tryPrompt)).toHaveText(system.tryPrompt);
});

test('Overview_WhenAddToBacklogIsClicked_ShouldShowTheKeyAsALink', async ({ mount, page }) => {
  let posts = 0;
  await page.route('**/api/projects/p1/design/system/checks/2.2/story', (route) => {
    posts += 1;
    return route.fulfill(json({ key: 'SHIP-77' }));
  });
  await mount(<OverviewHarness design={designSystemOk} />);

  await page.getByTestId(ids.addToBacklog).click();

  const link = page.getByTestId(ids.storyLink);
  await expect(link).toHaveText('SHIP-77 added');
  await expect(link).toHaveAttribute('href', '/p/SHIP/items/SHIP-77');
  await expect(page.getByTestId(ids.addToBacklog)).toHaveCount(0);
  expect(posts).toBe(1);
});

test('Overview_WhenAddToBacklogFails_ShouldShowTheErrorOnTheRow', async ({ mount, page }) => {
  await page.route('**/api/projects/p1/design/system/checks/2.2/story', (route) =>
    route.fulfill(json({ error: 'Conflict', code: 'conflict' }, 409)),
  );
  await mount(<OverviewHarness design={designSystemOk} />);

  await page.getByTestId(ids.addToBacklog).click();

  await expect(page.getByTestId(ids.checkRow).filter({ has: page.getByRole('alert') })).toHaveCount(
    1,
  );
  await expect(page.getByRole('alert')).toHaveText('Could not add this to the backlog.');
  await expect(page.getByTestId(ids.addToBacklog)).toBeEnabled();
});

test('Overview_WhenAStoryIsAlreadyThere_ShouldShowItInTheBacklog', async ({ mount, page }) => {
  const checks = ds2.checks.map((check) =>
    check.id === '2.2' ? { ...check, storyKey: 'SHIP-12' } : check,
  );
  await mount(<OverviewHarness design={withChecks(checks)} />);

  await expect(page.getByTestId(ids.storyLink)).toHaveText('SHIP-12 in the backlog');
  await expect(page.getByTestId(ids.addToBacklog)).toHaveCount(0);
  await expect(page.getByTestId(ids.copyFix)).toHaveCount(1);
});

test('Overview_WhenThereIsNoLockup_ShouldShowTheMarkAndTheName', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);

  const logo = page.getByTestId(ids.logo);
  await expect(logo.locator('b')).toHaveText('Aurora');
  await expect(logo.locator('img')).toHaveCount(1);
  await expect(logo).toHaveCSS('background-color', 'rgb(246, 248, 251)');
});

const lockup = (colour: string) =>
  `data:image/svg+xml;base64,${btoa(`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 4"><rect width="10" height="4" fill="${colour}"/></svg>`)}`;
const withLockups = (): DesignSystemDto =>
  withTiers(system.tiers, {
    logos: [
      ...system.logos,
      { key: 'lockup-light', path: 'l.svg', dataUri: lockup('#ff0000') },
      { key: 'lockup-dark', path: 'd.svg', dataUri: lockup('#00ff00') },
    ],
  });

test('Overview_WhenLight_ShouldUseTheLightLockupAndLightColours', async ({ mount, page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await mount(<OverviewHarness design={withLockups()} />);

  await expect(page.getByTestId(ids.logo).locator('img')).toHaveAttribute('src', lockup('#ff0000'));
  await expect(page.getByTestId(ids.logo)).toHaveCSS('background-color', 'rgb(246, 248, 251)');
  await expect(page.getByTestId(ids.palette).locator('i').first()).toHaveCSS(
    'background-color',
    'rgb(246, 248, 251)',
  );
});

test('Overview_WhenDark_ShouldUseTheDarkLockupAndDarkColours', async ({ mount, page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await mount(<OverviewHarness design={withLockups()} />);

  await expect(page.getByTestId(ids.logo).locator('img')).toHaveAttribute('src', lockup('#00ff00'));
  await expect(page.getByTestId(ids.logo)).toHaveCSS('background-color', 'rgb(16, 20, 26)');
  const strip = page.getByTestId(ids.palette).locator('i');
  await expect(strip).toHaveCount(4);
  await expect(strip.first()).toHaveCSS('background-color', 'rgb(16, 20, 26)');
});

test('Overview_ShouldDrawTheRailWithSourceLinks', async ({ mount, page }) => {
  await mount(<OverviewHarness design={designSystemOk} />);

  await expect(page.getByTestId(ids.agentFiles)).toContainText('tokens  design/tokens.css');
  const links = page.getByTestId(ids.sourceLinks);
  await expect(links.getByRole('link', { name: 'acme/aurora' })).toHaveAttribute(
    'href',
    'https://github.com/acme/aurora',
  );
  await expect(links.getByRole('link', { name: '98eaabd5' })).toHaveAttribute(
    'href',
    'https://github.com/acme/aurora/commit/98eaabd5',
  );
  await expect(links).toContainText('Every 10 minutes');
  await expect(links.getByRole('link', { name: 'Change in Settings' })).toBeVisible();
});

test('Overview_WhenAFilePathIsLong_ShouldKeepItInsideTheRail', async ({ mount, page }) => {
  const system = designSystemOk.system!;
  const path = 'src/Storefront.Client/src/pages/screenshots/baselines';
  const agentFiles = [...system.agentFiles, { label: 'screens', path }];
  await mount(
    <OverviewHarness design={{ ...designSystemOk, system: { ...system, agentFiles } }} />,
  );

  await expect(page.getByTestId(ids.agentFiles)).toContainText(path);
  const rail = await page.getByRole('complementary', { name: 'For agents' }).boundingBox();
  const files = await page.getByTestId(ids.agentFiles).boundingBox();
  if (!rail || !files) throw new Error('the rail and its files should render');
  expect(files.x + files.width).toBeLessThanOrEqual(rail.x + rail.width);
});

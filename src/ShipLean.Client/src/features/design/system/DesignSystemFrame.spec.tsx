import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from '../../../pages/screenshots/shoot';
import type { DesignSystemDto } from '@shiplean/core/api/design';
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { designOnShell } from '../ct/designShell';
import {
  designSystemBroken,
  designSystemBelowDs1,
  designSystemNoManifest,
  designSystemNoRepository,
  designSystemNotRead,
  designSystemOk,
  designSystemStale,
  designSystemUnreadable,
  designSystemUnreadableWithSystem,
} from '../ct/designSystemFixture';
import { designTestIds as ids } from '../testIds';

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

// Answers GET (and, when given, POST .../read) of the system route.
async function stubSystem(page: Page, get: DesignSystemDto, read?: DesignSystemDto) {
  await stubShell(page, designOnShell);
  await page.route('**/api/projects/p1/design/system', (route) => route.fulfill(json(get)));
  if (read !== undefined) {
    await page.route('**/api/projects/p1/design/system/read', async (route) => {
      await new Promise((resolve) => setTimeout(resolve, 300));
      await route.fulfill(json(read));
    });
  }
}

test('Frame_WhenOk_ShouldDrawTheBarWithTierPillAndTheBody', async ({ mount, page }) => {
  await stubSystem(page, designSystemOk);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  const bar = page.getByTestId(ids.sourceBar);
  await expect(page.getByTestId(ids.sourceName)).toHaveText('Aurora');
  await expect(page.getByTestId(ids.tierPill)).toHaveText('DS1 Tokens');
  await expect(page.getByTestId(ids.sourceText)).toHaveText(
    'from acme/aurora · main at 98eaabd5 · read 4 min ago',
  );
  await expect(bar.getByTestId(ids.readAgain)).toHaveText('Read again');
  await expect(page.getByTestId(ids.overviewBody)).toContainText('Aurora');
  await expect(page.getByTestId(ids.staleNote)).toHaveCount(0);
});

test('Frame_WhenTokensPage_ShouldDrawTheBodyWithoutReadAgain', async ({ mount, page }) => {
  await stubSystem(page, designSystemOk);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design/tokens' } });

  await expect(page.getByTestId(ids.sourceName)).toHaveText('Aurora');
  await expect(page.getByTestId(ids.tokensBody)).toContainText('Colour roles');
  await expect(page.getByTestId(ids.readAgain)).toHaveCount(0);
});

test('Frame_WhenBelowDs1_ShouldShowANeutralPill', async ({ mount, page }) => {
  await stubSystem(page, designSystemBelowDs1);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.tierPill)).toHaveText('Below DS1');
  await expect(page.getByTestId(ids.tierPill)).toHaveClass(/bg-sunken/);
});

test('Frame_WhenStale_ShouldKeepThePageAndShowTheNote', async ({ mount, page }) => {
  await stubSystem(page, designSystemStale);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  const note = page.getByTestId(ids.staleNote);
  await expect(note).toContainText('The newest manifest can’t be read.');
  await expect(note).toContainText('has a JSON error on line 18.');
  await expect(note).toContainText('Showing the last good copy, 98eaabd5 from 12 Dec.');
  await expect(page.getByTestId(ids.staleOpenFile)).toHaveAttribute(
    'href',
    'https://github.com/acme/aurora/blob/c41f07be/design/design-system.json',
  );
  await expect(page.getByTestId(ids.staleOpenFile)).toHaveAttribute('target', '_blank');
  await expect(page.getByTestId(ids.overviewBody)).toBeVisible();
});

test('Frame_WhenNoManifest_ShouldShowThePromptAndCopyIt', async ({ mount, page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await stubSystem(page, designSystemNoManifest);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.tierPill)).toHaveText('No manifest');
  await expect(page.getByTestId(ids.stateTitle)).toHaveText('No design system found yet');
  await expect(page.getByTestId(ids.setupPrompt)).toContainText('Add a design system manifest');
  await expect(page.getByTestId(ids.readAgain)).toBeVisible();
  await expect(page.getByTestId(ids.readStandard)).toHaveAttribute('target', '_blank');
  await expect(page.getByTestId(ids.readStandard)).toHaveAttribute(
    'href',
    'https://github.com/ShipLean/ShipLean/blob/main/docs/design-system.md',
  );
  await expect(page.getByTestId(ids.overviewBody)).toHaveCount(0);

  await page.getByTestId(ids.copyPrompt).click();
  await expect(page.getByText('Copied', { exact: true })).toBeVisible();
  const copied = await page.evaluate(() => navigator.clipboard.readText());
  expect(copied).toBe(designSystemNoManifest.setupPrompt);
});

test('Frame_WhenBroken_ShouldNameTheProblemAndOfferThePrompt', async ({ mount, page }) => {
  await stubSystem(page, designSystemBroken);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design/tokens' } });

  await expect(page.getByTestId(ids.tierPill)).toHaveText('Can’t read it');
  await expect(page.getByTestId(ids.stateProblem)).toHaveText(
    'design/design-system.json on main at c41f07be has a JSON error on line 18.',
  );
  await expect(page.getByTestId(ids.copyPrompt)).toBeVisible();
  await expect(page.getByTestId(ids.readStandard)).toBeVisible();
});

test('Frame_WhenNoRepository_ShouldSendTheAdminToSettings', async ({ mount, page }) => {
  await stubSystem(page, designSystemNoRepository);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.stateTitle)).toHaveText('No repository set');
  await expect(page.getByTestId(ids.stateCard)).toContainText(
    'ShipLean reads the design system from the project’s repository. A project admin sets it in Settings.',
  );
  await expect(page.getByTestId(ids.openSettings)).toHaveAttribute(
    'href',
    '/p/SHIP/settings/general',
  );
  await expect(page.getByTestId(ids.sourceBar)).toHaveCount(0);
});

test('Frame_WhenNotRead_ShouldReadNowAndShowTheAnswer', async ({ mount, page }) => {
  await stubSystem(page, designSystemNotRead, designSystemOk);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.tierPill)).toHaveText('Not read yet');
  await expect(page.getByTestId(ids.stateCard)).toContainText(
    'ShipLean hasn’t read this repository yet.',
  );
  const button = page.getByTestId(ids.readNow);
  await button.click();
  await expect(button).toBeDisabled();
  await expect(button).toHaveText('Reading…');
  await expect(page.getByTestId(ids.overviewBody)).toBeVisible();
  await expect(page.getByTestId(ids.stateCard)).toHaveCount(0);
});

test('Frame_WhenUnreadable_ShouldNameTheRepositoryAndReadAgain', async ({ mount, page }) => {
  await stubSystem(page, designSystemUnreadable, designSystemNoManifest);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.tierPill)).toHaveText('Can’t reach the repository');
  await expect(page.getByTestId(ids.stateCard)).toContainText(
    'ShipLean can’t read acme/aurora. Check that it exists and that the instance’s GitHub or GitLab token can read it.',
  );
  await page.getByTestId(ids.readAgain).click();
  await expect(page.getByTestId(ids.stateTitle)).toHaveText('No design system found yet');
});

test('Frame_WhenReadAgain_ShouldDisableItWhileReadingAndReplaceTheData', async ({
  mount,
  page,
}) => {
  await stubSystem(page, designSystemOk, designSystemStale);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  const button = page.getByTestId(ids.readAgain);
  await button.click();
  await expect(button).toBeDisabled();
  await expect(button).toHaveText('Reading…');
  await expect(page.getByTestId(ids.staleNote)).toBeVisible();
  await expect(button).toHaveText('Read again');
  await expect(button).toBeEnabled();
});

test('Frame_WhenLoadFails_ShouldShowTheErrorLineAndRetry', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  let calls = 0;
  await page.route('**/api/projects/p1/design/system', (route) => {
    calls += 1;
    return route.fulfill(
      calls === 1 ? json({ error: 'Boom', code: 'internal_error' }, 500) : json(designSystemOk),
    );
  });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.frameError)).toBeVisible();
  await page.getByTestId(ids.frameRetry).click();
  await expect(page.getByTestId(ids.overviewBody)).toBeVisible();
});

test('Frame_WhenDesignDisabled_ShouldShowDesignOff', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  await page.route('**/api/projects/p1/design/system', (route) =>
    route.fulfill(json({ error: 'Design is turned off.', code: 'design_disabled' }, 403)),
  );
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.designOff)).toBeVisible();
});

test('Frame_WhenLoading_ShouldDrawNothing', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  await page.route('**/api/projects/p1/design/system', async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 600));
    await route.fulfill(json(designSystemOk));
  });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.overviewPage)).toBeVisible();
  await expect(page.getByTestId(ids.sourceBar)).toHaveCount(0);
  await expect(page.getByTestId(ids.stateCard)).toHaveCount(0);
  await expect(page.getByTestId(ids.sourceBar)).toBeVisible();
});

test('Frame_WhenUnreadableWithASystem_ShouldKeepThePageAndNoteTheLastGoodCopy', async ({
  mount,
  page,
}) => {
  await stubSystem(page, designSystemUnreadableWithSystem);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/design' } });

  await expect(page.getByTestId(ids.staleNote)).toHaveText(
    'ShipLean can’t reach the repository. Showing the last good copy, 98eaabd5 from 12 Dec.',
  );
  await expect(page.getByTestId(ids.staleOpenFile)).toHaveCount(0);
  await expect(page.getByTestId(ids.overviewBody)).toBeVisible();
  await expect(page.getByTestId(ids.stateCard)).toHaveCount(0);
});

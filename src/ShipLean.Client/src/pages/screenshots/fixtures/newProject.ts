import { expect } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../../features/settings/testIds';
import type { Page } from '../shoot';
import { stubShell } from '../shellStub';

// What the new project form's page shots (desktop and phone) share: the form's reads, with a name typed so that the
// key is checked and the first sprint is named.
export const NEW_PROJECT_ROUTE = '/projects/new';

export async function arrangeNewProject(page: Page) {
  await stubShell(page);
  await page.route('**/api/projects/key-check**', (route) => {
    const key = new URL(route.request().url()).searchParams.get('key') ?? '';
    return route.fulfill({ json: { key, available: true, reason: null, alternatives: [] } });
  });
  await page.route('**/api/projects/first-sprint**', (route) =>
    route.fulfill({
      json: { name: 'Sprint 1', startDate: '2026-10-26', endDate: '2026-11-08', goal: '' },
    }),
  );
}

/** Fills in the name, unticks "Plan in sprints" when asked, and scrolls the box's panel into view. */
export async function fillNewProject(page: Page, sprints: boolean) {
  await page.getByTestId(ids.newProjectName).fill('Payments');
  await expect(page.getByTestId(ids.newProjectCreate)).toContainText('Create PAY');
  const box = page.getByTestId(ids.newProjectSprintsEnabled);
  if (sprints) await expect(page.getByTestId(ids.newProjectSprintStart)).toHaveValue('2026-10-26');
  else await box.uncheck();
  // The last thing on the form, so that the box and what it adds are both on screen.
  const last = sprints ? page.getByTestId(ids.newProjectSprintEnd) : box;
  await last.evaluate((el) => el.scrollIntoView({ block: 'end', behavior: 'instant' }));
  // No focus ring in either picture: the name has it after typing, the box after unticking.
  await page.getByTestId(ids.newProjectName).blur();
  await box.blur();
}

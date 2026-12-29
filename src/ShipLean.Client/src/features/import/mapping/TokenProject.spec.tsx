import { expect, test } from '@playwright/experimental-ct-react';
import type { MountResult } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { EstimateUnit } from '@shiplean/core/api/estimates';
import { ImportStepper } from '../stepper/ImportStepper';
import { connection, json, mappingDto, project, stubImport, stubMapping } from '../ct/fixtures';
import { importTestIds as ids } from '../testIds';

type Mount = (component: React.JSX.Element) => Promise<MountResult>;

const sentence = 'This project estimates in tokens. Points are imported and kept, but hidden.';

// Steps 1 to 3, then Next into Fields; returns once the projects list, which holds the unit, has answered.
async function openFields(mount: Mount, page: Page, estimateUnit: EstimateUnit) {
  await stubImport(page, connection);
  await page.route(`**/api/projects/${project.id}/jira/connection/test`, (route) =>
    json(route, { ok: true, who: { displayName: 'Priya Shah', email: null }, message: null }),
  );
  await page.route('**/api/projects', (route) => json(route, [{ ...project, estimateUnit }]));
  await stubMapping(page, mappingDto);
  const projects = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/projects');
  await mount(<ImportStepper project={{ ...project, estimateUnit }} />);
  await page.getByTestId(ids.test).click();
  await page.getByTestId(ids.next).click();
  await page.getByTestId(ids.projectRow).filter({ hasText: 'PLATFORM' }).click();
  await page.getByTestId(ids.next).click();
  await page.getByTestId(ids.next).click();
  await expect(page.getByTestId(ids.mappingStoryPoints)).toBeVisible();
  await projects;
}

test('Fields_WhenProjectInTokens_ShouldSayPointsAreKeptButHidden', async ({ mount, page }) => {
  await openFields(mount, page, 'tokens');
  await expect(page.getByTestId(ids.mappingTokensNote)).toHaveText(sentence);
});

test('Fields_WhenProjectInPoints_ShouldSayNothingAboutTokens', async ({ mount, page }) => {
  await openFields(mount, page, 'points');
  await expect(page.getByTestId(ids.mappingStoryPointsNote)).toBeVisible();
  await expect(page.getByTestId(ids.mappingTokensNote)).toHaveCount(0);
});

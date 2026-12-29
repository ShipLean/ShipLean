import { expect } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../features/settings/testIds';
import { MY_PROJECTS } from './fixtures/accountStubs';
import { stubInstanceAgents } from './fixtures/instanceAgentsStubs';
import { touchTestIds } from '../../touch/testIds';
import { stubShell } from './shellStub';
import { phonePageShots } from './shootPhone';
import type { Page } from './shoot';

// Adding a Cursor connection on a phone (mock-up A6, design/screens/cursor-agents-add-phone.*.png), with both rows
// above the form. Regenerate with scripts/update-page-shots.sh src/pages/screenshots/instanceAgents.phone.spec.tsx.

const arrange = async (page: Page) => {
  await stubShell(page, {
    me: {
      name: 'Priya Shah',
      email: 'priya@larkspur.dev',
      isInstanceAdmin: true,
      avatarColour: '#2f7fd8',
    },
    projects: MY_PROJECTS,
    instanceName: 'Larkspur Engineering',
  });
  await stubInstanceAgents(page);
};

phonePageShots([
  {
    name: 'cursor-agents-add-phone',
    route: '/instance/agents',
    shell: false,
    fullPage: true,
    arrange,
    ready: async (page) => {
      await expect(page.getByTestId(ids.agentsRow)).toHaveCount(2);
      await expect(page.getByTestId(ids.agentsConnectionHealth).nth(1)).toContainText(
        '12 minutes ago',
      );
    },
    act: async (page) => {
      await page.getByTestId(ids.agentsAdd).click();
      await page.getByTestId(ids.agentsTypeCursor).check();
      await page.getByTestId(ids.agentsFormName).fill('Cursor · eu-build pool');
      await page.getByTestId(ids.agentsFormKey).fill('key_0123456789abcdefghijklmn');
      await page.getByTestId(ids.agentsFormPool).fill('eu-build');
      await page.getByTestId(ids.agentsFormPool).blur();
      await expect(page.getByTestId(ids.agentsFormSave)).toBeEnabled();
      // A full-page capture draws the sticky top bar wherever the page was scrolled to, so it sat mid-page over the rows. Pin it
      // to the top of the page, where a phone shows it, and show the page from its top.
      await page.getByTestId(touchTestIds.topBar).evaluate((bar) => {
        bar.style.position = 'relative';
      });
      await page.evaluate(() => window.scrollTo(0, 0));
      await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
    },
  },
  {
    name: 'agent-runs-phone',
    route: '/instance/agents?run=r-demo',
    shell: false,
    arrange,
    ready: async (page) => {
      await expect(page.getByTestId(ids.agentRunsRow)).toHaveCount(5);
      await expect(page.getByTestId(ids.agentRunsDetail)).toBeVisible();
    },
    act: async (page) => {
      await page
        .getByTestId(ids.agentRuns)
        .evaluate((runs) => runs.scrollIntoView({ block: 'start' }));
    },
  },
]);

import { expect } from '@playwright/experimental-ct-react';
import { MY_PROJECTS } from './fixtures/accountStubs';
import { stubInstanceAgents, type AgentsStubOptions } from './fixtures/instanceAgentsStubs';
import { settingsTestIds as ids } from '../../features/settings/testIds';
import { stubShell } from './shellStub';
import { pageShots, type Page } from './shoot';

// Instance settings › Agents with a Cursor connection (SHIP-2688): the list next to a relay (A1), adding on a pool (A2),
// Cursor refusing the key (A3), editing (A4) and Test connection refused (A5). Mock-ups: design/screens/cursor-agents-*.png
// and instance-agents-cursor.*.png. Regenerate with scripts/update-page-shots.sh src/pages/screenshots/instanceAgents.spec.tsx.

const admin = {
  name: 'Priya Shah',
  email: 'priya@larkspur.dev',
  isInstanceAdmin: true,
  avatarColour: '#2f7fd8',
};

const arrange = (options: AgentsStubOptions = {}) =>
  async function (page: Page) {
    await stubShell(page, {
      me: admin,
      projects: MY_PROJECTS,
      instanceName: 'Larkspur Engineering',
    });
    await stubInstanceAgents(page, options);
  };

const ready = async (page: Page) => {
  await expect(page.getByTestId(ids.agentsRow)).toHaveCount(2);
  await expect(page.getByTestId(ids.agentsConnectionHealth)).toHaveCount(2);
  await expect(page.getByTestId(ids.agentsConnectionHealth).nth(1)).toContainText('12 minutes ago');
};

const cursorRow = (page: Page) =>
  page.getByTestId(ids.agentsRow).filter({
    has: page.getByTestId(ids.agentsName).filter({ hasText: 'Cursor · eu-build pool' }),
  });

const fillAdd = async (page: Page) => {
  await page.getByTestId(ids.agentsAdd).click();
  await page.getByTestId(ids.agentsTypeCursor).check();
  await page.getByTestId(ids.agentsFormName).fill('Cursor · eu-build pool');
  await page.getByTestId(ids.agentsFormKey).fill('key_0123456789abcdefghijklmn');
  await page.getByTestId(ids.agentsFormPool).fill('eu-build');
  await page.getByTestId(ids.agentsFormPool).blur();
};

// The form runs below the fold of the page's own scroller: bring all of it, down to Save, into the shot.
const showWholeForm = async (page: Page) => {
  await page
    .getByTestId(ids.agentsFormSave)
    .evaluate((save) => save.scrollIntoView({ block: 'end' }));
  await page.mouse.move(0, 0);
};

const reason =
  "Cursor refused this key: it has no agent scope. Create one with the agent scope in Cursor's team settings.";

pageShots([
  {
    name: 'cursor-agents-list',
    route: '/instance/agents',
    shell: false,
    arrange: arrange(),
    ready,
  },
  {
    name: 'instance-agents-cursor',
    route: '/instance/agents',
    shell: false,
    arrange: arrange(),
    ready,
    act: async (page) => {
      await fillAdd(page);
      await showWholeForm(page);
    },
  },
  {
    name: 'cursor-agents-key-error',
    route: '/instance/agents',
    shell: false,
    arrange: arrange({ refuseKey: reason }),
    ready,
    act: async (page) => {
      await fillAdd(page);
      await page.getByTestId(ids.agentsFormSave).click();
      await expect(page.getByTestId(ids.agentsFieldError)).toHaveText(reason);
      await showWholeForm(page);
    },
  },
  {
    name: 'cursor-agents-edit',
    route: '/instance/agents',
    shell: false,
    arrange: arrange(),
    ready,
    act: async (page) => {
      await cursorRow(page).getByTestId(ids.agentsEdit).click();
      await expect(page.getByTestId(ids.agentsFormModel).locator('option')).toHaveCount(3);
      await showWholeForm(page);
    },
  },
  {
    name: 'cursor-agents-test-refused',
    route: '/instance/agents',
    shell: false,
    arrange: arrange({
      testAnswer: {
        reached: false,
        httpStatus: 403,
        error:
          'Cursor refused a token for ana.lindqvist@example.com: they must be an active member of the Cursor team, and the key must have the agent scope.',
      },
    }),
    ready,
    act: async (page) => {
      await cursorRow(page).getByTestId(ids.agentsConnectionTest).click();
      await expect(page.getByTestId(ids.agentsConnectionTestResult)).toBeVisible();
      await page.mouse.move(0, 0);
    },
  },
  {
    name: 'agent-runs',
    route: '/instance/agents?run=r-demo',
    shell: false,
    arrange: arrange(),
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

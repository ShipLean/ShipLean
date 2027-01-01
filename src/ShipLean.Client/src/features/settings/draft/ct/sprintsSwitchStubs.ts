import type {
  ProjectSettingsDto,
  ProjectSettingsPut,
  SprintToCloseDto,
} from '@shiplean/core/api/projects';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import type { Page } from '../../../../pages/screenshots/shoot';
import { PROJECT_ID } from './projectDto';

export const running: SprintToCloseDto = {
  id: 's-24',
  name: 'Sprint 24',
  status: 'current',
};

export const ended: SprintToCloseDto = { id: 's-22', name: 'Sprint 22', status: 'past' };

const settings = (sprintsEnabled: boolean): ProjectSettingsDto => ({
  general: {
    key: 'SHIP',
    name: 'Storefront',
    description: 'Shop',
    workingDays: [1, 2, 3, 4, 5],
    agentConnectionId: null,
    repoUrl: null,
    repoBaseBranch: null,
    holidayCountry: null,
    agentConnections: [],
    bugSeverityWeights: { 1: 8, 2: 4, 3: 2, 4: 1 },
    uiSourceFolders: [],
    meetingsEnabled: false,
    sprintsEnabled,
    designEnabled: false,
    designReviewEnabled: false,
    ritualsEnabled: false,
    findingsEnabled: false,
    findingsAppName: null,
  },
  members: [],
  sprints: {
    velocityWindow: 5,
    velocityOverride: 21.5,
    sprintNaming: 'yearQuarterNumber',
    estimateUnit: 'points',
  },
  states: WORK_ITEM_TYPE_IDS.flatMap((type) => [
    { id: `${type}-new`, type, name: 'New', category: 'proposed' as const, order: 1, itemCount: 0 },
    {
      id: `${type}-done`,
      type,
      name: 'Done',
      category: 'completed' as const,
      order: 2,
      itemCount: 0,
    },
  ]),
});

/** The settings and the sprints to close. Closing through the dialog takes the first one off `toClose`. */
export async function stubSprintsSwitch(
  page: Page,
  {
    sprintsEnabled = true,
    toClose = [],
    refusal,
  }: { sprintsEnabled?: boolean; toClose?: SprintToCloseDto[]; refusal?: string } = {},
) {
  const puts: ProjectSettingsPut[] = [];
  let left = toClose;
  // A read after a save answers with what was saved, as the server does.
  let savedOn = sprintsEnabled;
  await page.route('**/api/holidays/countries', (route) => route.fulfill({ json: [] }));
  await page.route(`**/api/projects/${PROJECT_ID}/settings/sprints-to-close`, (route) =>
    route.fulfill({ json: left }),
  );
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, async (route) => {
    if (route.request().method() === 'GET') {
      await route.fulfill({ json: settings(savedOn) });
      return;
    }
    puts.push(route.request().postDataJSON() as ProjectSettingsPut);
    if (refusal !== undefined) {
      left = [running];
      await route.fulfill({
        status: 409,
        json: { error: refusal, code: 'conflict', field: 'sprintsEnabled' },
      });
      return;
    }
    savedOn = puts[puts.length - 1].general.sprintsEnabled !== false;
    await route.fulfill({ json: settings(savedOn) });
  });
  await page.route('**/api/sprints/*/rollover', async (route) => {
    const id = new URL(route.request().url()).pathname.split('/').at(-2);
    const sprint = toClose.find((s) => s.id === id) ?? running;
    if (route.request().method() === 'POST') left = left.filter((s) => s.id !== id);
    await route.fulfill({
      json: {
        sprint: { ...sprint, rolloverStatus: null, startDate: '2026-10-01', endDate: '2026-10-14' },
        status: 'pending',
        items: [],
        nextSprint: null,
        nextSprintCapacity: null,
        nextSprintPoints: 0,
        endsEarly: true,
      },
    });
  });
  await page.route('**/api/sprints/*/metrics', (route) =>
    route.fulfill({ json: { committed: 0, completed: 0 } }),
  );
  return puts;
}

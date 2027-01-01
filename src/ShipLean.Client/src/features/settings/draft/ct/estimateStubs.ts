import type { Page } from '../../../../pages/screenshots/shoot';
import type { EstimateSwitchDto, EstimateUnit } from '@shiplean/core/api/estimates';
import type { ProjectSettingsDto, ProjectSettingsPut } from '@shiplean/core/api/projects';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import { PROJECT_ID } from './projectDto';

const joel = {
  id: 'u-joel',
  name: 'Sam Lee',
  initials: 'SL',
  avatarColour: '#5b6b8c',
  photoUrl: null,
};

const settings = (estimateUnit: EstimateUnit, sprintsEnabled: boolean): ProjectSettingsDto => ({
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
  members: [{ user: joel, email: 'sam@shiplean.local', role: 'admin', status: 'active' }],
  sprints: { velocityWindow: 3, velocityOverride: 21.5, sprintNaming: 'number', estimateUnit },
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

/**
 * Settings, the projects list and the switch counts of one project. `counts` null answers the counts with a failure.
 * `hold` keeps a save unanswered until `release` is called.
 */
export async function stubEstimates(
  page: Page,
  {
    unit = 'points',
    counts = { taggedTasks: 412, pointedItems: 96 },
    hold = false,
    sprintsEnabled = true,
  }: {
    unit?: EstimateUnit;
    counts?: EstimateSwitchDto | null;
    hold?: boolean;
    sprintsEnabled?: boolean;
  } = {},
) {
  let saved = settings(unit, sprintsEnabled);
  let release = () => {};
  const held = new Promise<void>((resolve) => {
    release = resolve;
  });
  const puts: ProjectSettingsPut[] = [];
  await page.route('**/api/holidays/countries', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/projects', (route) =>
    route.fulfill({
      json: [{ id: PROJECT_ID, key: 'SHIP', estimateUnit: saved.sprints.estimateUnit }],
    }),
  );
  await page.route(`**/api/projects/${PROJECT_ID}/estimate-switch`, (route) =>
    counts === null
      ? route.fulfill({ status: 500, json: { message: 'No' } })
      : route.fulfill({ json: counts }),
  );
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, async (route) => {
    if (route.request().method() === 'PUT') {
      const body = route.request().postDataJSON() as ProjectSettingsPut;
      puts.push(body);
      if (hold) await held;
      saved = {
        ...saved,
        sprints: {
          ...body.sprints,
          estimateUnit: body.sprints.estimateUnit ?? saved.sprints.estimateUnit,
        },
      };
    }
    await route.fulfill({ json: saved });
  });
  return { puts, release: () => release() };
}

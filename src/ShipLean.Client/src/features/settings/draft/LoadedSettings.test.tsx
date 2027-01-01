import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, test, vi } from 'vitest';
import type { EstimateUnit } from '@shiplean/core/api/estimates';
import type {
  ProjectDto,
  ProjectSettingsDto,
  ProjectSettingsPut,
} from '@shiplean/core/api/projects';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import { componentTestIds } from '../../../components/testIds';
import { settingsTestIds as ids } from '../testIds';

const puts: ProjectSettingsPut[] = [];
vi.mock('../settingsApi', async (original) => ({
  ...(await original<typeof import('../settingsApi')>()),
  fetchHolidayCountries: () => Promise.resolve([]),
  saveProjectSettings: (_id: string, put: ProjectSettingsPut) => {
    puts.push(put);
    return Promise.resolve(settings('tokens', 5));
  },
}));
vi.mock('@shiplean/core/api/estimates', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/estimates')>()),
  getEstimateSwitch: () => Promise.resolve({ taggedTasks: 0, pointedItems: 0 }),
}));

const { LoadedSettings } = await import('./LoadedSettings');

// The project as this tab first read it: its velocity window is older than the loaded settings'.
const project = {
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  role: 'admin',
  velocityWindow: 3,
  velocityOverride: null,
} as ProjectDto;

function settings(estimateUnit: EstimateUnit, velocityWindow = 5): ProjectSettingsDto {
  return {
    general: {
      key: 'SHIP',
      name: 'Storefront',
      description: '',
      workingDays: [1, 2, 3, 4, 5],
      agentConnectionId: null,
      repoUrl: null,
      repoBaseBranch: null,
      holidayCountry: null,
      agentConnections: [],
      bugSeverityWeights: { 1: 8, 2: 4, 3: 2, 4: 1 },
      uiSourceFolders: [],
      meetingsEnabled: false,
      sprintsEnabled: true,
      designEnabled: false,
      designReviewEnabled: false,
      ritualsEnabled: false,
      findingsEnabled: false,
      findingsAppName: null,
    },
    members: [],
    sprints: { velocityWindow, velocityOverride: null, sprintNaming: 'number', estimateUnit },
    states: WORK_ITEM_TYPE_IDS.flatMap((type) =>
      (['proposed', 'completed'] as const).map((category, order) => ({
        id: `${type}-${category}`,
        type,
        name: category,
        category,
        order,
        itemCount: 0,
      })),
    ),
  };
}

function open() {
  vi.stubGlobal('matchMedia', () => ({
    matches: false,
    addEventListener: () => {},
    removeEventListener: () => {},
  }));
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const client = new QueryClient();
  const host = document.body.appendChild(document.createElement('div'));
  const root = createRoot(host);
  // The Estimates choice is on General, the velocity fields on Sprints & forecast.
  const render = (loaded: ProjectSettingsDto, tab: 'general' | 'sprints' = 'general') =>
    act(async () =>
      root.render(
        <QueryClientProvider client={client}>
          <MemoryRouter>
            <LoadedSettings
              project={project}
              settings={loaded}
              tab={tab}
              states={null}
              integrations={null}
              demos={null}
            />
          </MemoryRouter>
        </QueryClientProvider>,
      ),
    );
  const find = <T extends HTMLElement>(id: string) =>
    document.querySelector<T>(`[data-testid="${id}"]`);
  const click = (id: string) => act(async () => find(id)!.click());
  close = () => {
    act(() => root.unmount());
    host.remove();
  };
  return { render, find, click };
}

let close = () => {};
afterEach(() => close());

test('dialog_WhenATeammateMadeTheSameSwitch_ShouldNotComeBackByItself', async () => {
  const page = open();
  await page.render(settings('points'));
  await page.click(ids.estimateTokens);
  await page.click(ids.save);
  expect(page.find(componentTestIds.dialog)).not.toBeNull();

  await page.render(settings('tokens'));
  expect(page.find(componentTestIds.dialog)).toBeNull();
  await page.click(ids.estimatePoints);

  expect(page.find(componentTestIds.dialog)).toBeNull();
});

test('pickTokens_WhenAVelocityCannotBeSaved_ShouldPutBackTheLoadedSettingsValue', async () => {
  const page = open();
  const loaded = settings('points');
  await page.render(loaded, 'sprints');
  const input = page.find<HTMLInputElement>(ids.velocityWindow)!;
  await act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, '0');
    input.dispatchEvent(new Event('input', { bubbles: true }));
  });

  await page.render(loaded);
  await page.click(ids.estimateTokens);
  await page.click(ids.save);
  // The counts answer on a later tick, and Switch waits for them.
  await act(() => new Promise((resolve) => setTimeout(resolve, 10)));
  await page.click(ids.unitDialogConfirm);

  expect(puts.at(-1)?.sprints.velocityWindow).toBe(5);
});

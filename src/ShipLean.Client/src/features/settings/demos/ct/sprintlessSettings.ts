import type { Page } from 'playwright';
import type { ProjectDemoSettingsDto, ProjectDemoSettingsPut } from '@shiplean/core/api/demos';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import fixture from '../../../../../../ShipLean.TestSupport/DtoFixtures/demos/project-demo-settings.json' with { type: 'json' };
import { projectSettings } from '../../../../pages/screenshots/fixtures/workItemSettings';
import { SHELL_PROJECT, stubShell } from '../../../../pages/screenshots/shellStub';

// Project settings, Demos, as the app shows it: the shell's reads, the settings frame's and the tab's own.
export const demoSettings = fixture as ProjectDemoSettingsDto;

export const summary = (sprintsEnabled: boolean): ProjectSummaryDto => ({
  id: SHELL_PROJECT.id,
  key: SHELL_PROJECT.key,
  name: SHELL_PROJECT.name,
  role: SHELL_PROJECT.role,
  memberCount: SHELL_PROJECT.memberCount,
  isOnlyAdmin: false,
  meetingsEnabled: false,
  sprintsEnabled,
  designEnabled: false,
  designReviewEnabled: false,
  ritualsEnabled: false,
  findingsEnabled: false,
});

export async function stubDemoSettingsPage(
  page: Page,
  options: { sprintsEnabled: boolean; settings?: ProjectDemoSettingsDto; refusal?: string },
) {
  const settings = options.settings ?? demoSettings;
  const puts: ProjectDemoSettingsPut[] = [];
  await stubShell(page, { projects: [summary(options.sprintsEnabled)] });
  await page.route('**/api/projects/p1/settings', (route) =>
    route.fulfill({ json: projectSettings }),
  );
  await page.route('**/api/projects/p1/demo-settings', (route) => {
    if (route.request().method() !== 'PUT') return route.fulfill({ json: settings });
    const put = route.request().postDataJSON() as ProjectDemoSettingsPut;
    puts.push(put);
    return options.refusal === undefined
      ? route.fulfill({ json: { ...settings, automatic: put.automatic } })
      : route.fulfill({
          status: 400,
          json: { error: options.refusal, code: 'validation', field: 'environment' },
        });
  });
  return puts;
}

export const demoSettingsRoute = {
  hooksConfig: { fullWindow: true, route: '/p/SHIP/settings/demos' },
};

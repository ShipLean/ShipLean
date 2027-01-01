import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { ProjectSettingsDto, ProjectSummaryDto } from '@shiplean/core/api/projects';
import { AppRoutes } from '../../../AppRoutes';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import { projectSettings as shellSettings } from '../../../pages/screenshots/fixtures/workItemSettings';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { settingsTestIds as settings } from '../../settings/testIds';
import { stubRituals, type RitualReads } from '../ct/stubRituals';
import { ritualsTestIds as ids } from '../testIds';

const relay = { id: 'c-1', name: 'agent-relay', archived: false };

// The class of the label that belongs to the box: muted while the box can't be ticked, as the other muted text of the page.
const labelIsMuted = (page: Page) =>
  page
    .getByTestId(ids.settingsEnabled)
    .evaluate((input: HTMLInputElement) => input.labels?.[0]?.classList.contains('text-ink-muted'));

const summary = (ritualsEnabled: boolean): ProjectSummaryDto => ({
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  role: 'admin',
  memberCount: 5,
  isOnlyAdmin: false,
  meetingsEnabled: false,
  sprintsEnabled: true,
  designEnabled: false,
  designReviewEnabled: false,
  ritualsEnabled,
  findingsEnabled: false,
});

// Every type keeps a Proposed and a Completed state, so Save has nothing to refuse.
const projectSettings: ProjectSettingsDto = {
  ...shellSettings,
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
};

const withGeneral = (general: Partial<ProjectSettingsDto['general']>): ProjectSettingsDto => ({
  ...projectSettings,
  general: { ...projectSettings.general, ...general },
});

interface Arrangement {
  saved?: ProjectSettingsDto;
  role?: 'admin' | 'member';
  reads?: RitualReads;
  /** What the settings save answers; the default echoes the draft's switch back as saved. */
  save?: { status: number; json: unknown };
}

const arrange = async (page: Page, options: Arrangement = {}) => {
  const saved =
    options.saved ?? withGeneral({ agentConnectionId: relay.id, agentConnections: [relay] });
  const state = { settings: saved };
  await stubShell(page, {
    project: { role: options.role ?? 'admin' },
    projects: [summary(saved.general.ritualsEnabled)],
  });
  const { requests } = await stubRituals(page, options.reads);
  await page.route('**/api/projects', (route) =>
    route.fulfill({ json: [summary(state.settings.general.ritualsEnabled)] }),
  );
  await page.route('**/api/projects/p1/settings', async (route) => {
    if (route.request().method() === 'PUT') {
      const sent = route.request().postDataJSON() as { general: { ritualsEnabled?: boolean } };
      if (options.save !== undefined) {
        await route.fulfill({ status: options.save.status, json: options.save.json });
        return;
      }
      state.settings = withGeneral({
        ...state.settings.general,
        ritualsEnabled: sent.general.ritualsEnabled ?? state.settings.general.ritualsEnabled,
      });
    }
    await route.fulfill({ json: state.settings });
  });
  return { requests };
};

const open = '/p/SHIP/settings/rituals';

test('RitualsSettings_WhenTheProjectHasNoAgentConnection_ShouldDisableTheBoxAndLinkToGeneral', async ({
  mount,
  page,
}) => {
  const { requests } = await arrange(page, { saved: withGeneral({}) });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });

  const panel = page.getByTestId(ids.settingsPanel);
  await expect(panel).toContainText('Rituals');
  await expect(panel).toContainText('Admins only');
  await expect(panel).toContainText('Run prompts on a schedule in SHIP');
  await expect(panel).toContainText(
    'Adds Rituals to the side menu. Admins write prompts and choose when an agent runs them. Off for every project until an admin turns it on. Turning it off stops new runs and deletes nothing.',
  );
  await expect(page.getByTestId(ids.settingsEnabled)).not.toBeChecked();
  await expect(page.getByTestId(ids.settingsEnabled)).toBeDisabled();
  expect(await labelIsMuted(page)).toBe(true);
  await expect(page.getByTestId(ids.settingsNoConnection)).toHaveText(
    'This project has no agent connection. Choose one in the project’s General settings.Go to General',
  );
  await expect(page.getByTestId(ids.settingsGoToGeneral)).toHaveAttribute(
    'href',
    '/p/SHIP/settings/general',
  );
  await expect(panel).not.toContainText('Agent:');
  expect(requests).toEqual([]);

  await page.getByTestId(ids.settingsGoToGeneral).click();
  await expect(page.getByTestId(settings.generalAgentConnection)).toBeVisible();
});

test('RitualsSettings_WhenTheProjectHasAConnectionAndRitualsIsOff_ShouldNameItAndTickIntoTheDraftOnly', async ({
  mount,
  page,
}) => {
  const { requests } = await arrange(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });

  const box = page.getByTestId(ids.settingsEnabled);
  await expect(page.getByTestId(ids.settingsPanel)).toContainText('Agent: agent-relay, connected.');
  await expect(page.getByTestId(ids.settingsNoConnection)).toHaveCount(0);
  await expect(box).toBeEnabled();
  expect(await labelIsMuted(page)).toBe(false);
  await box.check();
  await expect(page.getByTestId(settings.unsaved)).toContainText('1 unsaved change');
  expect(requests).toEqual([]);

  await page.getByTestId(settings.discard).click();
  await expect(box).not.toBeChecked();
});

test('RitualsSettings_WhenRitualsIsOn_ShouldShowHowManyAreOnAndWhenTheNextRuns', async ({
  mount,
  page,
}) => {
  const { requests } = await arrange(page, {
    saved: withGeneral({
      agentConnectionId: relay.id,
      agentConnections: [relay],
      ritualsEnabled: true,
    }),
  });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });

  await expect(page.getByTestId(ids.settingsEnabled)).toBeChecked();
  await expect(page.getByTestId(ids.settingsPanel)).toContainText(
    'Agent: agent-relay, connected. 2 rituals on, next run Today 12:00.',
  );
  expect(requests.filter((r) => r.method === 'GET' && r.url.endsWith('/rituals'))).toHaveLength(1);
});

test('RitualsSettings_WhenRitualsIsOnAndTheConnectionHasGone_ShouldStillLetItBeUnticked', async ({
  mount,
  page,
}) => {
  const { requests } = await arrange(page, { saved: withGeneral({ ritualsEnabled: true }) });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });

  const box = page.getByTestId(ids.settingsEnabled);
  await expect(box).toBeChecked();
  await expect(box).toBeEnabled();
  await expect(page.getByTestId(ids.settingsNoConnection)).toBeVisible();
  await box.uncheck();
  await expect(page.getByTestId(settings.unsaved)).toContainText('1 unsaved change');
  await expect(box).toBeDisabled();
  expect(requests.filter((r) => r.url.endsWith('/rituals'))).toEqual([]);
});

test('RitualsSettings_WhenTheConnectionIsChosenButNotSaved_ShouldSayToSaveItFirst', async ({
  mount,
  page,
}) => {
  await arrange(page, { saved: withGeneral({ agentConnections: [relay] }) });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/settings/general' },
  });
  await page.getByTestId(settings.generalAgentConnection).selectOption(relay.id);
  await page.getByTestId(settings.tabRituals).click();

  await expect(page.getByTestId(ids.settingsEnabled)).toBeDisabled();
  await expect(page.getByTestId(ids.settingsNoConnection)).toContainText(
    'Save the connection you chose in General first, then turn Rituals on.',
  );
  await expect(page.getByTestId(ids.settingsPanel)).not.toContainText('connected');
});

test('RitualsSettings_WhenTheServerRefusesTheSwitch_ShouldShowItsErrorByTheBox', async ({
  mount,
  page,
}) => {
  await arrange(page, {
    save: {
      status: 400,
      json: {
        error: 'Rituals need an agent connection.',
        code: 'validation',
        field: 'ritualsEnabled',
      },
    },
  });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });
  await page.getByTestId(ids.settingsEnabled).check();
  await page.getByTestId(settings.save).click();

  const error = page.getByTestId(ids.settingsPanel).getByTestId(settings.fieldError);
  await expect(error).toHaveText('Rituals need an agent connection.');
  await expect(error).toHaveAttribute('data-field', 'ritualsEnabled');
  await expect(page.getByTestId(ids.settingsEnabled)).toBeChecked();
});

test('RitualsSettings_WhenAMemberOpensIt_ShouldShowTheBoxReadOnlyWithTheBanner', async ({
  mount,
  page,
}) => {
  await arrange(page, { role: 'member' });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });

  await expect(page.getByTestId(settings.readOnlyBanner)).toBeVisible();
  await expect(page.getByTestId(ids.settingsEnabled)).toBeDisabled();
  await expect(page.getByTestId(settings.save)).toHaveCount(0);
});

test('RitualsSettings_At390Px_ShouldNotScrollSideways', async ({ mount, page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await arrange(page, { saved: withGeneral({}) });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });

  await expect(page.getByTestId(ids.settingsNoConnection)).toBeVisible();
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  );
  expect(overflow).toBeLessThanOrEqual(0);
  const panel = await page.getByTestId(ids.settingsPanel).boundingBox();
  expect(panel!.x + panel!.width).toBeLessThanOrEqual(390);
});

test('RitualsSettings_AfterSavingTheSwitch_ShouldShowRitualsInTheMenuWithoutAReload', async ({
  mount,
  page,
}) => {
  await arrange(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: open } });

  await expect(page.getByTestId(ids.menuItem)).toHaveCount(0);
  await page.getByTestId(ids.settingsEnabled).check();
  await page.getByTestId(settings.save).click();

  await expect(page.getByTestId(ids.menuItem)).toBeVisible();
  await expect(page.getByTestId(ids.settingsPanel)).toContainText('2 rituals on');
});

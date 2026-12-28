import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../AppRoutes';
import { stubRituals, type RitualReads } from '../../features/rituals/ct/stubRituals';
import { ritualFixtures } from '../../features/rituals/fixtures';
import { ritualsTestIds as ids } from '../../features/rituals/testIds';
import { realtimeTestIds } from '../../features/realtime/testIds';
import { settingsTestIds } from '../../features/settings/testIds';
import {
  docsRitual,
  docsRitualId,
  docsRuns,
  fridayDetail,
  fridayRun,
  noRuns,
  noRunsRitual,
  nightlyRitual,
  nightlyRitualId,
  nightlyRuns,
  projectWithRituals,
  ritualsList,
  ritualsListAsMember,
  ritualsListBlocked,
  ritualsListEmpty,
  waitingDetail,
} from './fixtures/rituals';
import { projectSettings } from './fixtures/workItemSettings';
import { stubShell } from './shellStub';
import type { Page } from './shoot';

// The Rituals screens against their mock-ups (design/screens/rituals*.png, ritual*.png), light and dark. Each picture is
// mounted at the width its mock-up was drawn at (the mock-up PNG's width over its 2× scale). Three mock-ups show only the
// page's own area (rituals-empty, rituals-blocked) or one card (ritual-run-question): the first two are mounted with the
// side menu's 216 px added to the width. The card's picture is cut to the card and 8 px around it: the table cell's own
// padding is 10 px, so no part of the row above shows. The pictures also show the parts SHIP-2802 asks for: the form's four
// parts in ritual-form and the run's in ritual and ritual-run-question.
// Regenerate with scripts/update-page-shots.sh rituals.

const SIDE_MENU = 216;

interface RitualShot {
  /** Names the PNGs: the mock-up's name, or the state for a picture with no mock-up (SHIP-2807). */
  name: string;
  route: string;
  width: number;
  height: number;
  reads?: RitualReads;
  /** The summary the side menu reads: Rituals on (the default) or off. */
  ritualsEnabled?: boolean;
  role?: 'admin' | 'member';
  /** Stubs that only this picture needs. */
  arrange?: (page: Page) => Promise<void>;
  /** Resolves once the screen's own data is on screen. */
  ready: (page: Page) => Promise<void>;
  /** Changes the screen the way a person does before the picture. */
  act?: (page: Page) => Promise<void>;
  /** Cuts the picture to the card with this test id and 8 px around it. */
  card?: string;
}

const shots: RitualShot[] = [
  {
    name: 'rituals',
    route: '/p/SHIP/rituals',
    width: 1280,
    height: 483,
    reads: { list: ritualsList },
    ready: async (page) => {
      await expect(page.getByTestId(ids.row)).toHaveCount(ritualsList.rituals.length);
      await expect(page.getByTestId(ids.zoneNote)).toBeVisible();
    },
  },
  {
    name: 'rituals-empty',
    route: '/p/SHIP/rituals',
    width: 1000 + SIDE_MENU,
    height: 760,
    reads: { list: ritualsListEmpty },
    ready: async (page) => {
      await expect(page.getByTestId(ids.starter)).toHaveCount(3);
    },
  },
  {
    name: 'rituals-blocked',
    route: '/p/SHIP/rituals',
    width: 1000 + SIDE_MENU,
    height: 760,
    reads: { list: ritualsListBlocked },
    ready: async (page) => {
      await expect(page.getByTestId(ids.blocked)).toBeVisible();
      await expect(page.getByTestId(ids.row)).toHaveCount(3);
    },
  },
  {
    name: 'ritual',
    route: `/p/SHIP/rituals/${nightlyRitualId}?run=${fridayRun.id}`,
    width: 1280,
    height: 943,
    reads: { ritual: nightlyRitual, runs: nightlyRuns, run: fridayDetail },
    ready: async (page) => {
      await expect(page.getByTestId(ids.runRow)).toHaveCount(nightlyRuns.runs.length);
      await expect(page.getByTestId(ids.runClosing)).toBeVisible();
    },
  },
  {
    name: 'ritual-run-question',
    route: `/p/SHIP/rituals/${docsRitualId}?run=${waitingDetail.run.id}`,
    // 1216 px: the card is then 672 px wide, as in the mock-up.
    width: 1216,
    height: 900,
    reads: { ritual: docsRitual, runs: docsRuns, run: waitingDetail },
    ready: async (page) => {
      await expect(page.getByTestId(ids.runQuestion)).toBeVisible();
      await expect(page.getByTestId(ids.runReplyText)).toBeVisible();
    },
    card: ids.runPanel,
  },
  {
    name: 'ritual-form',
    route: '/p/SHIP/rituals/new?starter=dependencyCheck',
    width: 1280,
    height: 689,
    reads: { form: { ...ritualFixtures.form, ritual: null } },
    ready: async (page) => {
      await expect(page.getByTestId(ids.formPrompt)).not.toHaveValue('');
      await expect(page.getByTestId(ids.previewNextRun)).toHaveCount(5);
    },
    act: async (page) => {
      await page.getByTestId(ids.formName).fill('Nightly dependency check');
      // The name field has the focus after typing; the mock-up shows the form at rest.
      await page.getByTestId(ids.formName).blur();
    },
  },
  {
    name: 'ritual-settings',
    route: '/p/SHIP/settings/rituals',
    width: 1280,
    height: 391,
    ritualsEnabled: false,
    arrange: async (page) => {
      await page.route('**/api/projects/p1/settings', (route) =>
        route.fulfill({ json: projectSettings }),
      );
    },
    ready: async (page) => {
      await expect(page.getByTestId(ids.settingsPanel)).toBeVisible();
      await expect(page.getByTestId(ids.settingsNoConnection)).toBeVisible();
      await expect(page.getByTestId(settingsTestIds.unsaved)).toHaveCount(0);
    },
  },
  // No mock-up for these two (SHIP-2807).
  {
    name: 'rituals-member',
    route: '/p/SHIP/rituals',
    width: 1280,
    height: 560,
    role: 'member',
    reads: { list: ritualsListAsMember, mark: { count: 0 } },
    ready: async (page) => {
      await expect(page.getByTestId(ids.row)).toHaveCount(ritualsListAsMember.rituals.length);
      await expect(page.getByTestId(ids.newRitual)).toHaveCount(0);
    },
  },
  {
    name: 'ritual-no-runs',
    route: `/p/SHIP/rituals/${nightlyRitualId}`,
    width: 1280,
    height: 560,
    reads: { ritual: noRunsRitual, runs: noRuns },
    ready: async (page) => {
      await expect(page.getByTestId(ids.runsEmpty)).toBeVisible();
    },
  },
];

for (const shot of shots) {
  for (const theme of ['light', 'dark'] as const) {
    test(`Page_WhenOpened_ShouldMatchItsScreenshot_${shot.name}_${theme}`, async ({
      mount,
      page,
    }) => {
      await page.setViewportSize({ width: shot.width, height: shot.height });
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      const role = shot.role ?? 'admin';
      await stubShell(page, {
        project: { role },
        me: { avatarColour: '#2f7fd8' },
        projects: projectWithRituals(shot.ritualsEnabled ?? true, role),
      });
      await stubRituals(page, shot.reads);
      await shot.arrange?.(page);
      await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: shot.route } });
      await shot.ready(page);
      await shot.act?.(page);
      const liveDot = page.getByTestId(realtimeTestIds.liveDot);
      await expect(liveDot).toHaveAttribute('data-state', 'offline');

      let clip: { x: number; y: number; width: number; height: number } | undefined;
      if (shot.card !== undefined) {
        const box = (await page.getByTestId(shot.card).boundingBox())!;
        clip = { x: box.x - 8, y: box.y - 8, width: box.width + 16, height: box.height + 16 };
      }
      await expect(page).toHaveScreenshot(`${shot.name}.${theme}.png`, {
        animations: 'disabled',
        mask: [liveDot],
        clip,
      });
    });
  }
}

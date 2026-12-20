import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../AppRoutes';
import { stubRituals, type RitualReads } from '../../features/rituals/ct/stubRituals';
import { ritualFixtures } from '../../features/rituals/fixtures';
import { ritualsTestIds as ids } from '../../features/rituals/testIds';
import {
  docsRitual,
  docsRitualId,
  docsRuns,
  fridayDetail,
  fridayRun,
  nightlyRitual,
  nightlyRitualId,
  projectWithRituals,
  waitingDetail,
} from './fixtures/rituals';
import { nightlyPhoneRuns, ritualsPhoneList } from './fixtures/ritualsPhone';
import { realtimeTestIds } from '../../features/realtime/testIds';
import { liveDotMask } from './shootPhone';
import { stubShell } from './shellStub';

// The Rituals screens on a phone, light and dark. rituals-phone and ritual-phone are the mock-ups' pictures: drawn at 390 px
// wide (the phone project's scale 1, like every phone baseline), as tall as the mock-up PNG over its 2× scale. The form and a run that waits for an answer have no mock-up: they are
// taller than the screen, so the viewport is made as tall as the page and nothing is cut off.
// Regenerate with scripts/update-page-shots.sh rituals.phone.

interface PhoneShot {
  name: string;
  route: string;
  /** The viewport's height in CSS px (the width stays 390). */
  height: number;
  reads: RitualReads;
  ready: (page: Parameters<Parameters<typeof test>[2]>[0]['page']) => Promise<void>;
}

const shots: PhoneShot[] = [
  {
    name: 'rituals-phone',
    route: '/p/SHIP/rituals',
    height: 670,
    reads: { list: ritualsPhoneList },
    ready: async (page) => {
      await expect(page.getByTestId(ids.row)).toHaveCount(ritualsPhoneList.rituals.length);
    },
  },
  {
    name: 'ritual-phone',
    route: `/p/SHIP/rituals/${nightlyRitualId}?run=${fridayRun.id}`,
    height: 675,
    reads: { ritual: nightlyRitual, runs: nightlyPhoneRuns, run: fridayDetail },
    ready: async (page) => {
      await expect(page.getByTestId(ids.runRow)).toHaveCount(nightlyPhoneRuns.runs.length);
      await expect(page.getByTestId(ids.runClosing)).toBeVisible();
    },
  },
  // No mock-up.
  {
    name: 'ritual-form-phone',
    route: '/p/SHIP/rituals/new?starter=dependencyCheck',
    height: 2000,
    reads: { form: { ...ritualFixtures.form, ritual: null } },
    ready: async (page) => {
      await expect(page.getByTestId(ids.formPrompt)).not.toHaveValue('');
      await expect(page.getByTestId(ids.previewNextRun)).toHaveCount(5);
    },
  },
  {
    name: 'ritual-run-question-phone',
    route: `/p/SHIP/rituals/${docsRitualId}?run=${waitingDetail.run.id}`,
    height: 1100,
    reads: { ritual: docsRitual, runs: docsRuns, run: waitingDetail },
    ready: async (page) => {
      await expect(page.getByTestId(ids.runQuestion)).toBeVisible();
      await expect(page.getByTestId(ids.runReplyText)).toBeVisible();
    },
  },
];

for (const shot of shots) {
  for (const theme of ['light', 'dark'] as const) {
    test(`RitualsPhone_WhenOpened_ShouldMatchItsScreenshot_${shot.name}_${theme}`, async ({
      mount,
      page,
    }) => {
      expect(page.viewportSize()?.width, 'runs only in the CT phone project').toBe(390);
      await page.setViewportSize({ width: 390, height: shot.height });
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      await stubShell(page, { projects: projectWithRituals(true) });
      await stubRituals(page, shot.reads);
      await mount(<AppRoutes />, { hooksConfig: { route: shot.route } });
      await shot.ready(page);
      await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute(
        'data-state',
        'offline',
      );
      // Nothing scrolls sideways.
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
      );
      expect(overflow).toBeLessThanOrEqual(0);
      await expect(page).toHaveScreenshot(`${shot.name}.${theme}.png`, {
        animations: 'disabled',
        mask: await liveDotMask(page),
      });
    });
  }
}

import { expect, test } from '@playwright/experimental-ct-react';
import type { RitualRunState } from '@shiplean/core/api/rituals';
import { componentTestIds } from '../../../components/testIds';
import { ritualsTestIds as ids } from '../testIds';
import { RunStateChip } from './RunStateChip';

// The nine states of a run (design/ship-2676-rituals.html, "Every state a run can have"), each with its word and its tone, in
// light and dark. The word is always there: a state is never colour alone.
const states: Array<[RitualRunState, string, string]> = [
  ['starting', 'Starting', 'muted'],
  ['working', 'Working', 'accent'],
  ['needsInput', 'Needs input', 'warn'],
  ['completed', 'Completed', 'ok'],
  ['failed', 'Failed', 'danger'],
  ['stale', 'Stale', 'warn'],
  ['canceled', 'Canceled', 'muted'],
  ['skipped', 'Skipped', 'muted'],
  ['blocked', 'Blocked', 'danger'],
];

for (const scheme of ['light', 'dark'] as const) {
  for (const [state, label, tone] of states) {
    test(`RunStateChip_When${state}_ShouldShowItsWordAndTone_${scheme}`, async ({
      mount,
      page,
    }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await mount(<RunStateChip state={state} />);

      const chip = page.getByTestId(ids.runStateChip);
      await expect(chip).toHaveText(label);
      await expect(chip).toHaveAttribute('data-state', state);
      await expect(chip.getByTestId(componentTestIds.chip)).toHaveAttribute('data-tone', tone);
      const box = (await chip.boundingBox())!;
      expect(box.height).toBe(20);
    });
  }
}

import { expect, test } from '@playwright/experimental-ct-react';
import type { MockupLabel } from '@shiplean/core/api/design';
import { MockupLabelPill } from './MockupLabelPill';

const words: Record<MockupLabel, string> = {
  proposed: 'Proposed',
  inProgress: 'In progress',
  shipped: 'Shipped',
  dropped: 'Dropped',
};

for (const theme of ['light', 'dark'] as const) {
  for (const label of Object.keys(words) as MockupLabel[]) {
    test(`MockupLabelPill_When${label}In${theme}_ShouldShowItsWordsAndDot`, async ({
      mount,
      page,
    }) => {
      await page.evaluate((t) => document.documentElement.setAttribute('data-theme', t), theme);
      await mount(<MockupLabelPill label={label} testId="pill" />);
      const pill = page.getByTestId('pill');
      await expect(pill).toHaveText(words[label]);
      const dot = await pill.evaluate((el) => getComputedStyle(el, '::before').backgroundColor);
      expect(dot).not.toBe('rgba(0, 0, 0, 0)');
    });
  }
}

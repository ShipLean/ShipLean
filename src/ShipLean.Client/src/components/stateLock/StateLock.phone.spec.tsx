import type { StateLockDto } from '@shiplean/core/api/workItems';
import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds as ids } from '../testIds';
import { StateLockBar } from './StateLockBar';
import { StateLockChip } from './StateLockChip';

const lock: StateLockDto = {
  agentName: 'Release notes and changelog agent',
  phase: 'finishing',
  since: '2026-01-05T14:02:00+00:00',
  sinceLabel: '14:02',
  moveLabel: 'New → Waiting for customer feedback',
  startedLabel: 'today 14:02',
  sessionId: 'b3a1c1de-0000-4000-8000-000000000001',
};

for (const width of [390, 768]) {
  test(`StateLockBar_WhenOnAPhone_ShouldFitTheWindow at ${width}px`, async ({ mount, page }) => {
    const phone = width < 600;
    await page.setViewportSize({ width, height: 844 });
    await mount(
      <div>
        <StateLockBar lock={lock} onOpenSession={() => undefined} />
        <div className="grid px-3" style={{ width: 200 }}>
          <StateLockChip lock={lock} />
        </div>
      </div>,
    );
    const bar = page.getByTestId(ids.stateLockBar);
    await expect(bar).toContainText(
      'agent is finishing this. The state is locked until it is done.',
      { useInnerText: true },
    );
    const rest = 'You can still edit everything else.';
    if (phone) {
      await expect(bar).not.toContainText(rest, { useInnerText: true });
    } else {
      await expect(bar).toContainText(rest, { useInnerText: true });
    }
    expect(await bar.evaluate((el) => el.scrollWidth - el.clientWidth)).toBe(0);
    const button = (await page.getByTestId(ids.stateLockOpenSession).boundingBox())!;
    const text = await bar.evaluate((el) =>
      el.querySelector('[role="status"]')!.getBoundingClientRect().toJSON(),
    );
    expect(button.height).toBeGreaterThanOrEqual(32);
    if (phone) {
      await expect(bar).toHaveCSS('padding', '10px 12px');
      expect(button.y).toBeGreaterThanOrEqual(text.y + text.height);
      expect(button.x).toBe(text.x);
    } else {
      expect(button.x).toBeGreaterThanOrEqual(text.x + text.width);
    }
    const chip = (await page.getByTestId(ids.stateLockChip).boundingBox())!;
    expect(chip.width).toBeLessThanOrEqual(176);
  });
}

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
  sessionId: null,
};

for (const width of [390, 768]) {
  test(`StateLockBar_WhenOnAPhone_ShouldWrapInsideTheWindow at ${width}px`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 844 });
    await mount(
      <div>
        <StateLockBar lock={lock} />
        <div className="grid px-3" style={{ width: 200 }}>
          <StateLockChip lock={lock} />
        </div>
      </div>,
    );
    const bar = page.getByTestId(ids.stateLockBar);
    await expect(bar).toContainText('since 14:02. The state is locked until it is done.');
    await expect(bar).toHaveCSS('padding', '10px 12px');
    await expect(bar).toHaveCSS('align-items', 'flex-start');
    expect(await bar.evaluate((el) => el.scrollWidth - el.clientWidth)).toBe(0);
    const chip = (await page.getByTestId(ids.stateLockChip).boundingBox())!;
    expect(chip.width).toBeLessThanOrEqual(176);
  });
}

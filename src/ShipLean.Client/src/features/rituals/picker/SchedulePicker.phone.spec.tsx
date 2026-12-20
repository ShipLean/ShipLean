import { expect, test } from '@playwright/experimental-ct-react';
import type { RitualSchedule } from '@shiplean/core/api/rituals';
import { ritualsTestIds as ids } from '../testIds';
import { SchedulePickerHarness } from './ct/SchedulePickerHarness';

// The picker on a phone (390 px; the picture is 1280 px): every control is as large as the touch rule asks (32 px), the days
// wrap instead of scrolling sideways, and an error stays inside the width.
const base: RitualSchedule = {
  kind: 'daysOfWeek',
  time: '02:00',
  days: [1, 2, 3, 4, 5],
  dayOfMonth: null,
  everyHours: null,
  cron: null,
};
const kinds: RitualSchedule[] = [
  base,
  { ...base, kind: 'everyDay', days: null },
  { ...base, kind: 'monthly', days: null, dayOfMonth: 1 },
  { ...base, kind: 'everyHours', days: null, everyHours: 6 },
  { ...base, kind: 'custom', time: null, days: null, cron: '0 19 * * 0-4' },
];

for (const initial of kinds) {
  test(`every control is large enough to touch and nothing scrolls sideways: ${initial.kind}`, async ({
    mount,
    page,
  }) => {
    const component = await mount(
      <SchedulePickerHarness
        initial={initial}
        onChange={() => undefined}
        error="Enter a time from 00:00 to 23:59, and a very long message that has to wrap inside the width of the phone."
      />,
    );
    const controls = [
      ids.scheduleKind,
      ids.scheduleTime,
      ids.scheduleDay,
      ids.scheduleDayOfMonth,
      ids.scheduleEveryHours,
      ids.scheduleCron,
    ];
    for (const id of controls) {
      for (const handle of await component.getByTestId(id).all()) {
        const box = (await handle.boundingBox())!;
        expect(box.height, id).toBeGreaterThanOrEqual(32);
        expect(box.width, id).toBeGreaterThanOrEqual(32);
        expect(box.x + box.width, id).toBeLessThanOrEqual(390);
      }
    }
    for (const id of [ids.scheduleTime, ids.scheduleCron]) {
      for (const handle of await component.getByTestId(id).all()) {
        const clipped = await handle.evaluate((el) => el.scrollWidth > el.clientWidth);
        expect(clipped, `${id} clips its text`).toBe(false);
      }
    }
    const error = (await component.getByTestId(ids.scheduleError).boundingBox())!;
    expect(error.x + error.width).toBeLessThanOrEqual(390);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      390,
    );
  });
}

import { expect, test } from '@playwright/experimental-ct-react';
import type { RitualSchedule } from '@shiplean/core/api/rituals';
import { ritualsTestIds as ids } from '../testIds';
import { SchedulePickerHarness } from './ct/SchedulePickerHarness';

// The schedule part of the ritual form (design/screens/ritual-form.light.png). The picker only edits the schedule it is given:
// each spec reads what it handed to onChange. The spy lives in the test process, so a call arrives a moment after the action:
// the specs poll for it.
const weekdays: RitualSchedule = {
  kind: 'daysOfWeek',
  time: '02:00',
  days: [1, 2, 3, 4, 5],
  dayOfMonth: null,
  everyHours: null,
  cron: null,
};
const everyDay: RitualSchedule = {
  kind: 'everyDay',
  time: '09:30',
  days: null,
  dayOfMonth: null,
  everyHours: null,
  cron: null,
};
const custom: RitualSchedule = {
  kind: 'custom',
  time: null,
  days: null,
  dayOfMonth: null,
  everyHours: null,
  cron: '0 19 * * 0-4',
};

type Mounted = Awaited<ReturnType<typeof mountPicker>>;
async function mountPicker(
  mount: Parameters<Parameters<typeof test>[2]>[0]['mount'],
  initial: RitualSchedule,
  extra: { zoneLabel?: string; error?: string | null } = {},
) {
  const calls: RitualSchedule[] = [];
  const component = await mount(
    <SchedulePickerHarness initial={initial} onChange={(next) => calls.push(next)} {...extra} />,
  );
  return { component, calls };
}
const day = (m: Mounted, name: string) =>
  m.component.getByTestId(ids.scheduleDay).filter({ hasText: name });

test('shows the kind, the time and the zone beside it, and the days in the order of the picture', async ({
  mount,
}) => {
  const m = await mountPicker(mount, weekdays);
  await expect(m.component.getByTestId(ids.scheduleKind)).toHaveValue('daysOfWeek');
  await expect(m.component.getByTestId(ids.scheduleTime)).toHaveValue('02:00');
  await expect(m.component.getByTestId(ids.scheduleZone)).toHaveText('Bangkok');
  await expect(m.component.getByTestId(ids.scheduleDay)).toHaveText([
    'Mon',
    'Tue',
    'Wed',
    'Thu',
    'Fri',
    'Sat',
    'Sun',
  ]);
  await expect(day(m, 'Fri')).toHaveAttribute('aria-pressed', 'true');
  await expect(day(m, 'Sat')).toHaveAttribute('aria-pressed', 'false');
});

test('each kind calls onChange with the exact schedule', async ({ mount }) => {
  const m = await mountPicker(mount, everyDay);
  const kind = m.component.getByTestId(ids.scheduleKind);
  await kind.selectOption('daysOfWeek');
  await kind.selectOption('monthly');
  await kind.selectOption('everyHours');
  await kind.selectOption('custom');
  await kind.selectOption('everyDay');
  await expect
    .poll(() => m.calls)
    .toEqual([
      {
        kind: 'daysOfWeek',
        time: '09:30',
        days: [1],
        dayOfMonth: null,
        everyHours: null,
        cron: null,
      },
      { kind: 'monthly', time: '09:30', days: null, dayOfMonth: 1, everyHours: null, cron: null },
      {
        kind: 'everyHours',
        time: '09:30',
        days: null,
        dayOfMonth: null,
        everyHours: 4,
        cron: null,
      },
      { kind: 'custom', time: null, days: null, dayOfMonth: null, everyHours: null, cron: '' },
      {
        kind: 'everyDay',
        time: '09:30',
        days: null,
        dayOfMonth: null,
        everyHours: null,
        cron: null,
      },
    ]);
});

test('the day of the month and the hours between runs are chosen from their lists', async ({
  mount,
}) => {
  const monthly = await mountPicker(mount, { ...everyDay, kind: 'monthly', dayOfMonth: 5 });
  const dom = monthly.component.getByTestId(ids.scheduleDayOfMonth);
  await expect(dom.locator('option')).toHaveCount(27);
  await dom.selectOption('27');
  await expect
    .poll(() => monthly.calls)
    .toEqual([{ ...everyDay, kind: 'monthly', dayOfMonth: 27 }]);
});

test('every few hours offers 1, 2, 3, 4, 6, 8 and 12 and says starting at', async ({ mount }) => {
  const m = await mountPicker(mount, { ...everyDay, kind: 'everyHours', everyHours: 6 });
  const hours = m.component.getByTestId(ids.scheduleEveryHours);
  await expect(hours).toHaveValue('6');
  await expect(hours.locator('option')).toHaveText([
    'every hour',
    'every 2 hours',
    'every 3 hours',
    'every 4 hours',
    'every 6 hours',
    'every 8 hours',
    'every 12 hours',
  ]);
  await expect(m.component.getByTestId(ids.schedulePicker)).toContainText('starting at');
  await hours.selectOption('12');
  await expect.poll(() => m.calls).toEqual([{ ...everyDay, kind: 'everyHours', everyHours: 12 }]);
});

test('days work with the keyboard and are always sent sorted without duplicates', async ({
  mount,
  page,
}) => {
  const m = await mountPicker(mount, { ...weekdays, days: [5, 1] });
  await day(m, 'Sun').focus();
  await page.keyboard.press('Space');
  await day(m, 'Sat').focus();
  await page.keyboard.press('Enter');
  await day(m, 'Mon').focus();
  await page.keyboard.press('Space');
  await expect
    .poll(() => m.calls.map((c) => c.days))
    .toEqual([
      [0, 1, 5],
      [0, 1, 5, 6],
      [0, 5, 6],
    ]);
  await expect(day(m, 'Sat')).toHaveAttribute('aria-pressed', 'true');
  await expect(day(m, 'Mon')).toHaveAttribute('aria-pressed', 'false');
});

test('a day that arrives twice is sent once; the last day removed sends an empty list', async ({
  mount,
}) => {
  const m = await mountPicker(mount, { ...weekdays, days: [3, 3] });
  await day(m, 'Tue').click();
  await day(m, 'Tue').click();
  await day(m, 'Wed').click();
  await expect.poll(() => m.calls.map((c) => c.days)).toEqual([[2, 3], [3], []]);
});

test('a schedule that arrives with no days can pick one', async ({ mount }) => {
  const m = await mountPicker(mount, { ...weekdays, days: null });
  await expect(m.component.getByTestId(ids.scheduleDay).first()).toHaveAttribute(
    'aria-pressed',
    'false',
  );
  await day(m, 'Thu').click();
  await expect.poll(() => m.calls.map((c) => c.days)).toEqual([[4]]);
});

test('the time is passed on as typed, also when it is cleared or not a time', async ({ mount }) => {
  const m = await mountPicker(mount, weekdays);
  const time = m.component.getByTestId(ids.scheduleTime);
  await time.fill('');
  await time.fill('7:5');
  await time.fill('25:99');
  await expect.poll(() => m.calls.map((c) => c.time)).toEqual(['', '7:5', '25:99']);
  await expect.poll(() => m.calls[0]).toEqual({ ...weekdays, time: '' });
});

test('a time of null shows as empty', async ({ mount }) => {
  const m = await mountPicker(mount, { ...weekdays, time: null });
  await expect(m.component.getByTestId(ids.scheduleTime)).toHaveValue('');
});

test('the time is kept between kinds and the fields a kind does not use are null', async ({
  mount,
}) => {
  const m = await mountPicker(mount, weekdays);
  const kind = m.component.getByTestId(ids.scheduleKind);
  await kind.selectOption('monthly');
  await kind.selectOption('everyHours');
  await kind.selectOption('daysOfWeek');
  await expect.poll(() => m.calls.map((c) => c.time)).toEqual(['02:00', '02:00', '02:00']);
  await expect
    .poll(() => m.calls[0])
    .toEqual({
      kind: 'monthly',
      time: '02:00',
      days: null,
      dayOfMonth: 1,
      everyHours: null,
      cron: null,
    });
  await expect.poll(() => m.calls[2].days).toEqual([1]);
  await expect(m.component.getByTestId(ids.scheduleTime)).toHaveValue('02:00');
});

test('a custom schedule from the server has no time: another kind starts at 09:00', async ({
  mount,
}) => {
  const m = await mountPicker(mount, custom);
  const kind = m.component.getByTestId(ids.scheduleKind);
  await kind.selectOption('daysOfWeek');
  await expect(m.component.getByTestId(ids.scheduleTime)).toHaveValue('09:00');
  await kind.selectOption('custom');
  await kind.selectOption('monthly');
  await expect
    .poll(() => m.calls)
    .toEqual([
      {
        kind: 'daysOfWeek',
        time: '09:00',
        days: [1],
        dayOfMonth: null,
        everyHours: null,
        cron: null,
      },
      { kind: 'custom', time: null, days: null, dayOfMonth: null, everyHours: null, cron: '' },
      { kind: 'monthly', time: '09:00', days: null, dayOfMonth: 1, everyHours: null, cron: null },
    ]);
});

test('custom sends no time and the picker remembers the last one for the way back', async ({
  mount,
}) => {
  const m = await mountPicker(mount, weekdays);
  const kind = m.component.getByTestId(ids.scheduleKind);
  await m.component.getByTestId(ids.scheduleTime).fill('04:15');
  await kind.selectOption('custom');
  await kind.selectOption('everyHours');
  await expect
    .poll(() => m.calls.map((c) => [c.kind, c.time]))
    .toEqual([
      ['daysOfWeek', '04:15'],
      ['custom', null],
      ['everyHours', '04:15'],
    ]);
});

test('a time cleared by the person is remembered as typed, not replaced', async ({ mount }) => {
  const m = await mountPicker(mount, weekdays);
  const kind = m.component.getByTestId(ids.scheduleKind);
  await m.component.getByTestId(ids.scheduleTime).fill('');
  await kind.selectOption('custom');
  await kind.selectOption('everyDay');
  await expect.poll(() => m.calls.map((c) => c.time)).toEqual(['', null, '']);
});

test('custom cron shows the cron, says UTC, has no time and passes on what is typed', async ({
  mount,
}) => {
  const m = await mountPicker(mount, custom);
  const cron = m.component.getByTestId(ids.scheduleCron);
  await expect(cron).toHaveValue('0 19 * * 0-4');
  await expect(m.component.getByTestId(ids.scheduleZone)).toHaveText('UTC');
  await expect(m.component.getByTestId(ids.scheduleTime)).toHaveCount(0);
  await expect(m.component.getByTestId(ids.scheduleDay)).toHaveCount(0);
  await cron.fill('');
  await cron.fill('not a cron');
  await expect
    .poll(() => m.calls)
    .toEqual([
      { ...custom, cron: '' },
      { ...custom, cron: 'not a cron' },
    ]);
});

test('the cron field is not shown for the other kinds', async ({ mount }) => {
  const m = await mountPicker(mount, everyDay);
  await expect(m.component.getByTestId(ids.scheduleCron)).toHaveCount(0);
  await expect(m.component.getByTestId(ids.scheduleDayOfMonth)).toHaveCount(0);
  await expect(m.component.getByTestId(ids.scheduleEveryHours)).toHaveCount(0);
  await expect(m.component.getByTestId(ids.scheduleDay)).toHaveCount(0);
});

test('an error shows below the fields, is read out, and none shows without one', async ({
  mount,
}) => {
  const none = await mountPicker(mount, weekdays);
  await expect(none.component.getByTestId(ids.scheduleError)).toHaveCount(0);
  await none.component.unmount();
  const m = await mountPicker(mount, weekdays, { error: 'Pick at least one day.' });
  const error = m.component.getByTestId(ids.scheduleError);
  await expect(error).toHaveText('Pick at least one day.');
  await expect(error).toHaveAttribute('role', 'alert');
  await expect(m.component.getByTestId(ids.scheduleKind)).toHaveAttribute('aria-invalid', 'true');
  const fields = (await m.component.getByTestId(ids.scheduleDay).first().boundingBox())!;
  const text = (await error.boundingBox())!;
  expect(text.y).toBeGreaterThan(fields.y + fields.height - 1);
});

test('the hint shows for every kind, below the error, and the error may say the same words', async ({
  mount,
}) => {
  const hint = 'Runs must be at least 1 hour apart.';
  const count = async (m: Mounted) =>
    ((await m.component.getByTestId(ids.schedulePicker).textContent()) ?? '').split(hint).length -
    1;
  for (const initial of [
    weekdays,
    everyDay,
    custom,
    { ...everyDay, kind: 'monthly', dayOfMonth: 3 } as RitualSchedule,
  ]) {
    const m = await mountPicker(mount, initial);
    expect(await count(m), initial.kind).toBe(1);
    await m.component.unmount();
  }
  const m = await mountPicker(mount, weekdays, { error: hint });
  expect(await count(m)).toBe(2);
  const text = (await m.component.getByTestId(ids.schedulePicker).textContent()) ?? '';
  expect(text.endsWith(hint)).toBe(true);
});

test('every field is described by the error and the hint, or by the hint alone', async ({
  mount,
}) => {
  const names = [
    ids.scheduleKind,
    ids.scheduleTime,
    ids.scheduleDay,
    ids.scheduleDayOfMonth,
    ids.scheduleEveryHours,
    ids.scheduleCron,
  ];
  const read = async (m: Mounted, id: string) =>
    m.component
      .getByTestId(id)
      .first()
      .evaluate((el) => {
        const tokens = (el.getAttribute('aria-describedby') ?? '')
          .split(' ')
          .filter((t) => t !== '');
        return tokens.map((t) => document.getElementById(t)?.textContent ?? null);
      });
  const hint = 'Runs must be at least 1 hour apart.';
  const plain = await mountPicker(mount, weekdays);
  expect(await read(plain, ids.scheduleKind)).toEqual([hint]);
  expect(await read(plain, ids.scheduleTime)).toEqual([hint]);
  await plain.component.unmount();
  for (const [initial, error] of [
    [weekdays, 'Pick at least one day.'],
    [{ ...everyDay, kind: 'monthly', dayOfMonth: 3 } as RitualSchedule, 'Pick at least one day.'],
    [
      { ...everyDay, kind: 'everyHours', everyHours: 4 } as RitualSchedule,
      'Pick at least one day.',
    ],
    [custom, 'The cron has 4 fields.'],
  ] as const) {
    const m = await mountPicker(mount, initial, { error });
    for (const id of names) {
      if ((await m.component.getByTestId(id).count()) === 0) continue;
      expect(await read(m, id), id).toEqual([error, hint]);
    }
    await m.component.unmount();
  }
});

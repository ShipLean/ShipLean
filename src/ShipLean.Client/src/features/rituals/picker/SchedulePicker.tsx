import { useId, useRef } from 'react';
import type { RitualSchedule, RitualScheduleKind } from '@shiplean/core/api/rituals';
import { ritualsTestIds as ids } from '../testIds';

const kinds: readonly { id: RitualScheduleKind; label: string }[] = [
  { id: 'everyDay', label: 'Every day' },
  { id: 'daysOfWeek', label: 'On days of the week' },
  { id: 'monthly', label: 'Once a month' },
  { id: 'everyHours', label: 'Every few hours' },
  { id: 'custom', label: 'Custom cron (UTC)' },
];

// The order on screen is the picture's (Monday first); the data is 0 Sunday to 6 Saturday.
const weekDays: readonly { day: number; label: string }[] = [
  { day: 1, label: 'Mon' },
  { day: 2, label: 'Tue' },
  { day: 3, label: 'Wed' },
  { day: 4, label: 'Thu' },
  { day: 5, label: 'Fri' },
  { day: 6, label: 'Sat' },
  { day: 0, label: 'Sun' },
];

const monthDays = Array.from({ length: 27 }, (_, index) => index + 1);
const hourSteps = [1, 2, 3, 4, 6, 8, 12];

// What a kind starts with when the schedule has nothing for it yet (a schedule can arrive with these fields null).
const startDay = 1;
const startDayOfMonth = 1;
const startEveryHours = 4;

// The form's own default time, for a custom schedule (which has none) that changes to a kind that needs one.
const startTime = '09:00';
const hint = 'Runs must be at least 1 hour apart.';

const hoursLabel = (hours: number) => (hours === 1 ? 'every hour' : `every ${hours} hours`);

const controlClass =
  'field touch:min-h-(--touch-target) touch:text-[length:var(--text-input-touch)]';
const dayClass =
  'btn w-[38px] !px-0 aria-pressed:border-signal aria-pressed:bg-signal-soft aria-pressed:font-bold';

/** The days sorted by number, each once. */
function normalized(days: readonly number[]): number[] {
  return [...new Set(days)].sort((a, b) => a - b);
}

/**
 * The schedule for another kind: a field the new kind doesn't use is null, one it uses keeps its value or starts. Custom has no
 * time, so the time the picker had is `remembered` for the way back; a custom schedule that never had one starts at 09:00.
 */
function withKind(
  value: RitualSchedule,
  kind: RitualScheduleKind,
  remembered: string | null,
): RitualSchedule {
  const time =
    kind === 'custom' ? null : value.kind === 'custom' ? (remembered ?? startTime) : value.time;
  return {
    kind,
    time,
    days:
      kind === 'daysOfWeek' ? (value.days === null ? [startDay] : normalized(value.days)) : null,
    dayOfMonth: kind === 'monthly' ? (value.dayOfMonth ?? startDayOfMonth) : null,
    everyHours: kind === 'everyHours' ? (value.everyHours ?? startEveryHours) : null,
    cron: kind === 'custom' ? (value.cron ?? '') : null,
  };
}

// The schedule part of the ritual form (design/screens/ritual-form.light.png). It only edits the schedule it is given: the
// server says whether it is right (`error`), and the text, the cron and the next runs are the form's.
export function SchedulePicker({
  value,
  onChange,
  zoneLabel,
  error,
}: {
  value: RitualSchedule;
  onChange: (value: RitualSchedule) => void;
  zoneLabel: string;
  error: string | null;
}) {
  const errorId = useId();
  const hintId = useId();
  // The last time the schedule had before it became custom.
  const lastTime = useRef<string | null>(null);
  const invalid = error === null ? undefined : true;
  const describedBy = error === null ? hintId : `${errorId} ${hintId}`;
  const days = value.days === null ? [] : normalized(value.days);
  const custom = value.kind === 'custom';
  const toggle = (day: number) =>
    onChange({
      ...value,
      days: days.includes(day)
        ? days.filter((existing) => existing !== day)
        : normalized([...days, day]),
    });

  return (
    <div
      data-testid={ids.schedulePicker}
      data-kind={value.kind}
      className="grid gap-2 text-[length:var(--text-sm)]"
    >
      <div className="flex flex-wrap items-center gap-2">
        <select
          data-testid={ids.scheduleKind}
          aria-label="How often"
          aria-invalid={invalid}
          aria-describedby={describedBy}
          className={controlClass}
          value={value.kind}
          onChange={(event) => {
            const next = event.target.value as RitualScheduleKind;
            if (value.kind !== 'custom') lastTime.current = value.time;
            onChange(withKind(value, next, lastTime.current));
          }}
        >
          {kinds.map((kind) => (
            <option key={kind.id} value={kind.id}>
              {kind.label}
            </option>
          ))}
        </select>
        {value.kind === 'monthly' && (
          <>
            <span>on day</span>
            <select
              data-testid={ids.scheduleDayOfMonth}
              aria-label="Day of the month"
              aria-invalid={invalid}
              aria-describedby={describedBy}
              className={controlClass}
              value={value.dayOfMonth ?? ''}
              onChange={(event) => onChange({ ...value, dayOfMonth: Number(event.target.value) })}
            >
              {monthDays.map((day) => (
                <option key={day} value={day}>
                  {day}
                </option>
              ))}
            </select>
          </>
        )}
        {value.kind === 'everyHours' && (
          <select
            data-testid={ids.scheduleEveryHours}
            aria-label="Hours between runs"
            aria-invalid={invalid}
            aria-describedby={describedBy}
            className={controlClass}
            value={value.everyHours ?? ''}
            onChange={(event) => onChange({ ...value, everyHours: Number(event.target.value) })}
          >
            {hourSteps.map((hours) => (
              <option key={hours} value={hours}>
                {hoursLabel(hours)}
              </option>
            ))}
          </select>
        )}
        {!custom && (
          <>
            <span>{value.kind === 'everyHours' ? 'starting at' : 'at'}</span>
            <input
              data-testid={ids.scheduleTime}
              aria-label="Time, 24-hour"
              aria-invalid={invalid}
              aria-describedby={describedBy}
              inputMode="numeric"
              maxLength={5}
              spellCheck={false}
              className={`${controlClass} w-[58px] touch:w-[80px]`}
              value={value.time ?? ''}
              onChange={(event) => onChange({ ...value, time: event.target.value })}
            />
            <span data-testid={ids.scheduleZone} className="text-ink-muted">
              {zoneLabel}
            </span>
          </>
        )}
        {custom && (
          <>
            <input
              data-testid={ids.scheduleCron}
              aria-label="Cron expression, UTC"
              aria-invalid={invalid}
              aria-describedby={describedBy}
              spellCheck={false}
              className={`${controlClass} w-[200px] max-w-full font-mono`}
              value={value.cron ?? ''}
              onChange={(event) => onChange({ ...value, cron: event.target.value })}
            />
            <span data-testid={ids.scheduleZone} className="text-ink-muted">
              UTC
            </span>
          </>
        )}
      </div>
      {value.kind === 'daysOfWeek' && (
        <div role="group" aria-label="Days" className="flex flex-wrap gap-1">
          {weekDays.map(({ day, label }) => (
            <button
              key={day}
              type="button"
              data-testid={ids.scheduleDay}
              data-day={day}
              aria-pressed={days.includes(day)}
              aria-describedby={describedBy}
              className={dayClass}
              onClick={() => toggle(day)}
            >
              {label}
            </button>
          ))}
        </div>
      )}
      {error !== null && (
        <p
          id={errorId}
          role="alert"
          data-testid={ids.scheduleError}
          className="m-0 text-[length:var(--text-xs)] text-alert"
        >
          {error}
        </p>
      )}
      <p
        id={hintId}
        className="m-0 -mt-[3px] text-[length:var(--text-xs)] text-ink-muted touch:mt-0"
      >
        {hint}
      </p>
    </div>
  );
}

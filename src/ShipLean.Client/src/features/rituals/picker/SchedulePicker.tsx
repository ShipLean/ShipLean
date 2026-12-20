import type { RitualSchedule } from '@shiplean/core/api/rituals';
import { ritualsTestIds } from '../testIds';

// TODO: the schedule picker: the kind, the time in the person's zone, the days, the day of the month, every N hours or a UTC cron.
export function SchedulePicker({
  value,
  zoneLabel,
  error,
}: {
  value: RitualSchedule;
  onChange: (value: RitualSchedule) => void;
  zoneLabel: string;
  error: string | null;
}) {
  return (
    <div
      data-testid={ritualsTestIds.schedulePicker}
      data-kind={value.kind}
      data-zone={zoneLabel}
      data-error={error ?? undefined}
    />
  );
}

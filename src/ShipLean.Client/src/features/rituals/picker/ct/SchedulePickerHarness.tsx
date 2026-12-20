import { useState } from 'react';
import type { RitualSchedule } from '@shiplean/core/api/rituals';
import { SchedulePicker } from '../SchedulePicker';

// The picker as a form holds it: the value lives here, and every change is also handed to `onChange` so a spec can read it.
export function SchedulePickerHarness({
  initial,
  zoneLabel = 'Bangkok',
  error = null,
  onChange,
}: {
  initial: RitualSchedule;
  zoneLabel?: string;
  error?: string | null;
  onChange: (value: RitualSchedule) => void;
}) {
  const [value, setValue] = useState(initial);
  return (
    <div className="w-[min(100%,560px)] p-4">
      <SchedulePicker
        value={value}
        zoneLabel={zoneLabel}
        error={error}
        onChange={(next) => {
          setValue(next);
          onChange(next);
        }}
      />
    </div>
  );
}

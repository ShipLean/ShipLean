import type { FormProps } from './formProps';
import { Panel } from '../draft/Panel';
import { FirstSprintFields } from './FirstSprintFields';
import { SprintsChoice } from './SprintsChoice';
import { WorkingDaysField } from './WorkingDaysField';

export function SchedulePanel({ form, patch }: FormProps) {
  return (
    <Panel title={form.sprintsEnabled ? 'Working days and first sprint' : 'Working days'}>
      <div className="grid gap-1 text-[length:var(--text-sm)] text-ink-muted">
        Working days
        <WorkingDaysField form={form} patch={patch} />
        {form.sprintsEnabled ? <span>Burndown and sprint dates skip the other days.</span> : null}
      </div>
      <SprintsChoice form={form} patch={patch} />
      {form.sprintsEnabled ? <FirstSprintFields form={form} patch={patch} /> : null}
    </Panel>
  );
}

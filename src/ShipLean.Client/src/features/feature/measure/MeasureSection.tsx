import { useState } from 'react';
import { inputClass } from '../../workItem/form/inputClasses';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { featureTestIds as ids } from '../testIds';
import { MeasureFields } from './MeasureFields';
import { MeasureView } from './MeasureView';

// The Feature's measure, between the goal and the decisions (feature-measure.html). Like the goal it edits the form's
// draft; Save sends it, and a refusal shows at the part the server named.
export function MeasureSection({
  item,
  base,
  draft,
  changed,
  setField,
  saveError,
}: FeatureRegionProps) {
  const [editing, setEditing] = useState(false);
  const error = saveError?.field?.split('.')[0] === 'measure' ? saveError : null;
  return (
    <section
      data-testid={ids.measure}
      aria-label="Measure"
      className="-ml-4 grid grid-cols-[minmax(0,1fr)] rounded-panel border border-edge bg-panel pt-3 pr-4 pb-3.5 pl-[15px] touch:ml-0 touch:px-3"
    >
      <header className="flex items-center gap-2">
        <h2 className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
          Measure
        </h2>
        {changed.includes('measure') ? (
          <span
            role="img"
            aria-label="Unsaved change"
            className="size-1.5 rounded-full bg-signal"
          />
        ) : null}
        {editing || error ? null : (
          <button
            type="button"
            data-testid={ids.measureEdit}
            className="ml-auto h-6 rounded-control px-2 text-[length:var(--text-xs)] text-signal hover:bg-signal-soft touch:h-8 touch:min-w-[var(--touch-target)]"
            onClick={() => setEditing(true)}
          >
            Edit
          </button>
        )}
      </header>
      {editing || error ? (
        <MeasureFields
          measure={draft.measure}
          stored={base.measure}
          error={error}
          inputClass={`${inputClass} w-full min-w-0 touch:h-[var(--touch-target)]`}
          onChange={(measure) => setField({ measure })}
        />
      ) : (
        <MeasureView measure={draft.measure} stored={item.measure?.result ?? null} />
      )}
    </section>
  );
}

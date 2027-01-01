import type { FeatureMeasure, FeatureMeasureResult } from '@shiplean/core/api/workItems';
import { featureTestIds as ids } from '../testIds';
import { measureParts, withPart, withResult, type MeasurePart } from './measureDraft';

interface Refusal {
  message: string;
  field: string | null;
}

const answers = [
  { text: 'Not known', value: '', met: null },
  { text: 'Met', value: 'met', met: true },
  { text: 'Not met', value: 'notMet', met: false },
] as const;

const labelClass = 'grid min-w-0 content-start gap-1 text-[length:var(--text-xs)] text-ink-muted';
const fullClass = `${labelClass} col-span-full`;

function Message({ refusal, at }: { refusal: Refusal | null; at: string }) {
  return refusal?.field === at ? (
    <span
      role="alert"
      data-testid={ids.measureError}
      className="text-[length:var(--text-sm)] text-alert"
    >
      {refusal.message}
    </span>
  ) : null;
}

// The seven fields of the measure being edited. `error` is a refused save; its message sits under the part it names.
export function MeasureFields({
  measure,
  stored,
  error,
  inputClass,
  onChange,
}: {
  measure: FeatureMeasure | null;
  stored: FeatureMeasureResult | null;
  error: Refusal | null;
  inputClass: string;
  onChange: (measure: FeatureMeasure | null) => void;
}) {
  const parts = measureParts(measure);
  const result = parts.result;
  const invalid = (at: string) => error?.field === at;
  const text = (part: MeasurePart, label: string, testId: string, className: string) => (
    <label className={className}>
      {label}
      <input
        data-testid={testId}
        aria-invalid={invalid(`measure.${part}`)}
        className={inputClass}
        value={parts[part]}
        onChange={(event) => onChange(withPart(measure, part, event.target.value))}
      />
      <Message refusal={error} at={`measure.${part}`} />
    </label>
  );
  const setResult = (patch: Partial<FeatureMeasureResult>) =>
    onChange(withResult(measure, patch, stored));
  return (
    <div className="mt-2 grid grid-cols-[repeat(3,minmax(0,1fr))] gap-x-3 gap-y-2.5 touch:grid-cols-[minmax(0,1fr)]">
      {/* It can be 300 characters, so it wraps as it is typed; it is still one line, without breaks. */}
      <label className={fullClass}>
        What we measure
        <textarea
          data-testid={ids.measureWhat}
          aria-invalid={invalid('measure.what')}
          rows={1}
          className={`${inputClass} field-sizing-content h-auto! resize-none py-1 leading-[18px] touch:leading-[22px]`}
          value={parts.what}
          onKeyDown={(event) => {
            if (event.key === 'Enter') event.preventDefault();
          }}
          onChange={(event) =>
            onChange(withPart(measure, 'what', event.target.value.replace(/[\r\n]+/g, ' ')))
          }
        />
        <Message refusal={error} at="measure.what" />
      </label>
      {text('today', 'Today', ids.measureToday, labelClass)}
      {text('target', 'Target', ids.measureTarget, labelClass)}
      {text('by', 'By', ids.measureBy, labelClass)}
      {text('source', 'Where the number comes from', ids.measureSource, fullClass)}
      <label className={labelClass}>
        Result
        <input
          data-testid={ids.measureValue}
          aria-invalid={invalid('measure.result.value')}
          placeholder="Not measured yet"
          className={inputClass}
          value={result?.value ?? ''}
          onChange={(event) => setResult({ value: event.target.value })}
        />
        <Message refusal={error} at="measure.result.value" />
      </label>
      <label className={labelClass}>
        Measured on
        <input
          type="date"
          data-testid={ids.measureOn}
          aria-invalid={invalid('measure.result.on')}
          className={inputClass}
          value={result?.on ?? ''}
          onChange={(event) => setResult({ on: event.target.value })}
        />
        <Message refusal={error} at="measure.result.on" />
      </label>
      <label className={labelClass}>
        Met the target?
        <select
          data-testid={ids.measureMet}
          className={inputClass}
          value={answers.find((answer) => answer.met === (result?.met ?? null))?.value}
          onChange={(event) =>
            setResult({
              met: answers.find((answer) => answer.value === event.target.value)?.met ?? null,
            })
          }
        >
          {answers.map((answer) => (
            <option key={answer.value} value={answer.value}>
              {answer.text}
            </option>
          ))}
        </select>
      </label>
      <div className="col-span-full empty:hidden">
        <Message refusal={error} at="measure" />
      </div>
    </div>
  );
}

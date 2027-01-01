import type { ReactNode } from 'react';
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

const errorId = (at: string) => `feature-${at.replaceAll('.', '-')}-error`;

function Message({ refusal, at }: { refusal: Refusal | null; at: string }) {
  return refusal?.field === at ? (
    <span
      id={errorId(at)}
      data-testid={ids.measureError}
      className="text-[length:var(--text-sm)] text-alert"
    >
      {refusal.message}
    </span>
  ) : null;
}

// A labelled field and, under it, its refusal: outside the label, so the field's name stays its name. The form's banner
// already announces the same text.
function Field({
  label,
  at,
  refusal,
  className = labelClass,
  children,
}: {
  label: string;
  at?: string;
  refusal: Refusal | null;
  className?: string;
  children: ReactNode;
}) {
  return (
    <div className={className}>
      <label className={labelClass}>
        {label}
        {children}
      </label>
      {at ? <Message refusal={refusal} at={at} /> : null}
    </div>
  );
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
  stored: FeatureMeasure | null;
  error: Refusal | null;
  inputClass: string;
  onChange: (measure: FeatureMeasure | null) => void;
}) {
  const parts = measureParts(measure);
  const result = parts.result;
  const refused = (at: string) => ({
    'aria-invalid': error?.field === at,
    'aria-describedby': error?.field === at ? errorId(at) : undefined,
  });
  const setPart = (part: MeasurePart, value: string) =>
    onChange(withPart(measure, part, value, stored));
  const text = (part: MeasurePart, label: string, testId: string, className: string) => (
    <Field label={label} at={`measure.${part}`} refusal={error} className={className}>
      <input
        data-testid={testId}
        {...refused(`measure.${part}`)}
        className={inputClass}
        value={parts[part]}
        onChange={(event) => setPart(part, event.target.value)}
      />
    </Field>
  );
  const setResult = (patch: Partial<FeatureMeasureResult>) =>
    onChange(withResult(measure, patch, stored));
  return (
    <div className="mt-2 grid grid-cols-[repeat(3,minmax(0,1fr))] gap-x-3 gap-y-2.5 touch:grid-cols-[minmax(0,1fr)]">
      {/* It can be 300 characters, so it wraps as it is typed; it is still one line, without breaks. */}
      <Field label="What we measure" at="measure.what" refusal={error} className={fullClass}>
        <textarea
          data-testid={ids.measureWhat}
          {...refused('measure.what')}
          rows={1}
          className={`${inputClass} field-sizing-content h-auto! resize-none py-1 leading-[18px] touch:leading-[22px]`}
          value={parts.what}
          onKeyDown={(event) => {
            if (event.key === 'Enter') event.preventDefault();
          }}
          onChange={(event) => setPart('what', event.target.value.replace(/[\r\n]+/g, ' '))}
        />
      </Field>
      {text('today', 'Today', ids.measureToday, labelClass)}
      {text('target', 'Target', ids.measureTarget, labelClass)}
      {text('by', 'By', ids.measureBy, labelClass)}
      {text('source', 'Where the number comes from', ids.measureSource, fullClass)}
      <Field label="Result" at="measure.result.value" refusal={error}>
        <input
          data-testid={ids.measureValue}
          {...refused('measure.result.value')}
          placeholder="Not measured yet"
          className={inputClass}
          value={result?.value ?? ''}
          onChange={(event) => setResult({ value: event.target.value })}
        />
      </Field>
      <Field label="Measured on" at="measure.result.on" refusal={error}>
        <input
          type="date"
          data-testid={ids.measureOn}
          {...refused('measure.result.on')}
          className={inputClass}
          value={result?.on ?? ''}
          onChange={(event) => setResult({ on: event.target.value })}
        />
      </Field>
      <Field label="Met the target?" refusal={error}>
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
      </Field>
      <div className="col-span-full empty:hidden">
        <Message refusal={error} at="measure" />
      </div>
    </div>
  );
}

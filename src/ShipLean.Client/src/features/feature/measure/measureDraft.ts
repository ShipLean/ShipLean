import type {
  FeatureMeasure,
  FeatureMeasureDto,
  FeatureMeasureResult,
} from '@shiplean/core/api/workItems';

// The measure as the form's draft holds it: the server's shape without the day's label, and null when wholly blank.

export type MeasurePart = 'what' | 'today' | 'target' | 'by' | 'source';

const noResult: FeatureMeasureResult = { value: '', on: '', met: null };

const blank: FeatureMeasure = {
  what: '',
  today: '',
  target: '',
  by: '',
  source: '',
  result: null,
};

// Keys are written in one order everywhere: the draft compares measures as JSON text.
const ordered = (measure: FeatureMeasure): FeatureMeasure => ({
  what: measure.what,
  today: measure.today,
  target: measure.target,
  by: measure.by,
  source: measure.source,
  result: measure.result
    ? { value: measure.result.value, on: measure.result.on, met: measure.result.met }
    : null,
});

export const draftMeasureOf = (measure: FeatureMeasureDto | null): FeatureMeasure | null =>
  measure ? ordered(measure) : null;

const collapsed = (measure: FeatureMeasure): FeatureMeasure | null => {
  const parts = [measure.what, measure.today, measure.target, measure.by, measure.source];
  return measure.result === null && parts.every((part) => part === '') ? null : ordered(measure);
};

export const measureParts = (measure: FeatureMeasure | null): FeatureMeasure => measure ?? blank;

export const withPart = (
  measure: FeatureMeasure | null,
  part: MeasurePart,
  value: string,
): FeatureMeasure | null => collapsed({ ...measureParts(measure), [part]: value });

/**
 * One result field changed. A new value needs a day of its own, so the first keystroke away from the stored value drops
 * the stored day and answer; typing the stored value again brings them back.
 */
export function withResult(
  measure: FeatureMeasure | null,
  patch: Partial<FeatureMeasureResult>,
  stored: FeatureMeasureResult | null,
): FeatureMeasure | null {
  const current = measureParts(measure);
  const before = current.result ?? noResult;
  let result = { ...before, ...patch };
  if (stored && patch.value !== undefined) {
    if (before.value === stored.value && patch.value !== stored.value) {
      result = { ...result, on: '', met: null };
    } else if (patch.value === stored.value && before.on === '') {
      result = { ...result, on: stored.on, met: stored.met };
    }
  }

  const empty = result.value === '' && result.on === '' && result.met === null;
  return collapsed({ ...current, result: empty ? null : result });
}

/** What a save sends: a day nobody typed is left out, and the server answers that the result needs one. */
export function measureToSend(measure: FeatureMeasure | null): FeatureMeasure | null {
  if (measure?.result?.on !== '') return measure;
  const { value, met } = measure.result;
  return { ...measure, result: { value, met } as FeatureMeasureResult };
}

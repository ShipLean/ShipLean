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

// Whether the measure asks for something else than the stored one: another thing measured, or another target.
const goalMoved = (measure: FeatureMeasure, stored: FeatureMeasure): boolean =>
  measure.what.trim() !== stored.what || measure.target.trim() !== stored.target;

/**
 * One of the five parts changed. The stored answer to "Met the target?" was about the stored target, so the first
 * keystroke away from it (or from what is measured) drops the answer, as the server does for an agent; typing the stored
 * text again brings it back. An answer picked after the change stays.
 */
export function withPart(
  measure: FeatureMeasure | null,
  part: MeasurePart,
  value: string,
  stored: FeatureMeasure | null,
): FeatureMeasure | null {
  const before = measureParts(measure);
  const after = { ...before, [part]: value };
  if (!stored?.result || !after.result) return collapsed(after);
  const moved = goalMoved(after, stored);
  if (moved && !goalMoved(before, stored)) {
    return collapsed({ ...after, result: { ...after.result, met: null } });
  }
  const sameResult = after.result.value === stored.result.value && after.result.met === null;
  if (!moved && goalMoved(before, stored) && sameResult) {
    return collapsed({ ...after, result: { ...after.result, met: stored.result.met } });
  }
  return collapsed(after);
}

/**
 * One result field changed. A new value needs a day of its own, so the first keystroke away from the stored value drops
 * the stored day and answer; typing the stored value again brings them back (the answer only for the stored target).
 */
export function withResult(
  measure: FeatureMeasure | null,
  patch: Partial<FeatureMeasureResult>,
  stored: FeatureMeasure | null,
): FeatureMeasure | null {
  const current = measureParts(measure);
  const before = current.result ?? noResult;
  let result = { ...before, ...patch };
  if (stored?.result && patch.value !== undefined) {
    const was = stored.result;
    if (before.value === was.value && patch.value !== was.value) {
      result = { ...result, on: '', met: null };
    } else if (patch.value === was.value && before.on === '') {
      result = { ...result, on: was.on, met: goalMoved(current, stored) ? null : was.met };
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

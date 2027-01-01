import type { FeatureMeasure, FeatureMeasureResultDto } from '@shiplean/core/api/workItems';
import { featureTestIds as ids } from '../testIds';

const chipClass = 'rounded-full px-[9px] py-0.5 text-[length:var(--text-xs)] font-semibold';
const metClass = `${chipClass} bg-[color-mix(in_srgb,var(--color-ok)_20%,transparent)] text-[var(--color-ok)]`;
const notMetClass = `${chipClass} bg-[color-mix(in_srgb,var(--color-warn)_20%,transparent)] text-[var(--color-warn)]`;

// The draft's measure as it reads. The day's label is the server's, so a day not saved yet shows as it was typed.
export function MeasureView({
  measure,
  stored,
}: {
  measure: FeatureMeasure | null;
  stored: FeatureMeasureResultDto | null;
}) {
  if (!measure) {
    return (
      <p
        data-testid={ids.measureEmpty}
        className="mt-1 mb-0 text-[length:var(--text-md)] text-ink-muted"
      >
        No measure yet. Planning this Feature needs one.
      </p>
    );
  }

  const { result } = measure;
  const cells = [
    ['Today', measure.today],
    ['Target', measure.target],
    ['By', measure.by],
    ['Where the number comes from', measure.source],
  ] as const;
  return (
    <>
      <p
        data-testid={ids.measureWhatView}
        className="mt-1 mb-2.5 max-w-[780px] text-[length:var(--text-md)] break-words text-ink"
      >
        {measure.what}
      </p>
      <dl
        data-testid={ids.measureCells}
        className="m-0 grid grid-cols-[repeat(3,minmax(0,1fr))_minmax(0,1.6fr)] gap-x-4 border-t border-edge pt-[9px] touch:grid-cols-2 touch:gap-y-2.5"
      >
        {cells.map(([label, value]) => (
          <div key={label}>
            <dt className="text-[length:var(--text-xs)] text-ink-muted">{label}</dt>
            <dd className="m-0 text-[length:var(--text-base)] font-semibold break-words text-ink">
              {value}
            </dd>
          </div>
        ))}
      </dl>
      {result ? (
        <p
          data-testid={ids.measureResult}
          className="mt-2.5 mb-0 flex flex-wrap items-center gap-2 border-t border-edge pt-2.5 text-[length:var(--text-base)]"
        >
          {result.met === null ? null : (
            <span data-testid={ids.measureChip} className={result.met ? metClass : notMetClass}>
              {result.met ? 'Met' : 'Not met'}
            </span>
          )}
          <span className="font-semibold break-words text-ink">{result.value}</span>
          <span className="text-ink-muted">
            measured {stored?.on === result.on ? stored.onLabel : result.on}
          </span>
        </p>
      ) : null}
    </>
  );
}

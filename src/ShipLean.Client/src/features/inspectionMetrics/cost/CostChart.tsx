import type { InspectionPeriodCostDto, InspectionPeriodDto } from '@shiplean/core/api/views';
import { useWidth } from '../chart/useWidth';
import { namesByQuarter, weekColumns } from '../chart/weekColumns';
import type { PeriodUnit } from '../periodWords';
import { inspectionMetricsTestIds as ids } from '../testIds';

/** The plot's height in px; each bar is a share of it against the tallest. */
const PLOT = 160;
/** The room a week's label needs: "12 with runs". */
const LABEL_ROOM = 72;

/**
 * Mean tokens per task per period (design costChart): one bar each, the server's label above it, the period's short name
 * and how many tasks had runs below. A running period is dashed; a period from before the store kept runs has no bar and
 * reads "—". Narrow weeks label only every few columns.
 */
export function CostChart({
  periods,
  costs,
  unit,
}: {
  periods: readonly InspectionPeriodDto[];
  costs: readonly InspectionPeriodCostDto[];
  unit: PeriodUnit;
}) {
  const [ref, width] = useWidth();
  const rows = periods.flatMap((period) => {
    const cost = costs.find((c) => c.periodId === period.id);
    return cost === undefined ? [] : [{ period, stats: cost.stats }];
  });
  const max = Math.max(1, ...rows.map((r) => r.stats.tokensPerTask ?? 0));
  const weeks = unit === 'week' ? weekColumns(rows.length, width, LABEL_ROOM) : null;
  const gap = weeks?.dense ? 'gap-0' : 'gap-2';
  const column = weeks === null ? '' : 'min-w-0 whitespace-nowrap';
  // A label centred closer to the left edge than half its room would stick out of the panel; the newest ends at the edge.
  const labelled = (index: number) =>
    weeks === null ||
    (weeks.labelled(index) &&
      (index === rows.length - 1 || (index + 0.5) * weeks.column >= LABEL_ROOM / 2));
  // The newest label ends at the chart's edge instead of spilling over it.
  const side = (index: number) =>
    weeks?.compact && index === rows.length - 1 ? 'items-end' : 'items-center';
  const byQuarter = namesByQuarter(
    weeks,
    rows.map((r) => r.period),
  );
  return (
    <div ref={ref}>
      <div
        data-testid={ids.costChart}
        role="img"
        aria-label={`Mean tokens per task per ${unit === 'week' ? 'week' : 'period'}`}
        className={`flex items-end border-b border-edge ${gap}`}
        style={{ height: PLOT + 24 }}
      >
        {rows.map(({ period, stats }, index) => (
          <div
            key={period.id}
            data-testid={ids.costChartBar}
            data-period-id={period.id}
            title={`${period.name}: ${stats.tokensPerTaskLabel} per task`}
            className={`flex flex-1 flex-col justify-end ${side(index)} ${column}`}
          >
            {stats.kept ? (
              <>
                {labelled(index) && !weeks?.dense && (
                  <b className="mb-1 text-[length:var(--text-xs)] tabular-nums">
                    {stats.tokensPerTaskLabel}
                  </b>
                )}
                <span
                  className={`block w-full max-w-10 ${
                    weeks?.dense
                      ? ''
                      : `rounded-t-[3px] border ${period.inProgress ? 'border-dashed' : ''}`
                  }`}
                  style={{
                    borderColor: 'var(--type-feature)',
                    height: ((stats.tokensPerTask ?? 0) / max) * PLOT,
                    background:
                      period.inProgress && !weeks?.dense
                        ? undefined
                        : 'color-mix(in srgb, var(--type-feature) 45%, transparent)',
                  }}
                />
              </>
            ) : (
              <span
                data-testid={ids.costNotKept}
                hidden={!labelled(index) || weeks?.dense}
                title="Before the store kept agent runs"
                className="mb-1 text-[length:var(--text-xs)] text-ink-muted"
              >
                —
              </span>
            )}
          </div>
        ))}
      </div>
      <div className={`flex pt-1 ${gap}`}>
        {rows.map(({ period, stats }, index) => (
          <div
            key={period.id}
            className={`flex flex-1 flex-col text-[length:var(--text-xs)] tabular-nums ${side(index)} ${column}`}
          >
            {labelled(index) && (
              <>
                <span data-testid={ids.chartAxisName} className="font-medium">
                  {byQuarter ? period.quarter : period.shortName}
                  {period.inProgress && !weeks?.compact && (
                    <span className="text-ink-muted"> · so far</span>
                  )}
                </span>
                <span className="text-ink-muted">
                  {period.inProgress && weeks?.compact
                    ? 'so far'
                    : stats.kept
                      ? `${stats.tasksWithRuns} with runs`
                      : 'not kept'}
                </span>
              </>
            )}
          </div>
        ))}
      </div>
    </div>
  );
}

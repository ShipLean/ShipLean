import type { InspectionPeriodDto, InspectionQualityStatsDto } from '@shiplean/core/api/views';
import { useWidth } from '../chart/useWidth';
import { weekColumns } from '../chart/weekColumns';
import type { PeriodUnit } from '../periodWords';
import { inspectionMetricsTestIds as ids } from '../testIds';
import {
  FOUND_HATCH,
  per100,
  SEVERITY_FILLS,
  SEVERITY_LABELS,
  SEVERITY_PARTS,
  severityCount,
} from './severity';

/** The plot's height in px; each count is a share of it against the tallest bar (at least 4, so one bug isn't full height). */
const PLOT = 160;
const MIN_SCALE = 4;
/** The room a week's label needs: "12 Oct" or "Q4 2026". */
const LABEL_ROOM = 48;

const total = (q: InspectionQualityStatsDto) => q.escaping + q.foundBeforeRelease;

/** More quarters than this and a week's day and month could be any year's, so the axis names the quarter instead. */
const QUARTERS_NAMED_BY_DATE = 4;

/**
 * The chart under its title and legend. Escaping bugs per period, stacked by the server's severity counts (sev 1 at the
 * bottom), found-before-release bugs as a dashed box on top. The count sits above each bar; the period's short name and
 * its per-100-merged-PRs below. Narrow weeks label only every few columns, and hatch the box, which the legend follows.
 */
export function QualityChartPanel({
  periods,
  unit,
}: {
  periods: readonly InspectionPeriodDto[];
  unit: PeriodUnit;
}) {
  const [ref, width] = useWidth();
  const shown = periods.filter(
    (period): period is InspectionPeriodDto & { quality: InspectionQualityStatsDto } =>
      period.quality !== null,
  );
  const scale = Math.max(MIN_SCALE, ...shown.map((p) => total(p.quality)));
  const px = (n: number) => (n / scale) * PLOT;
  const weeks = unit === 'week' ? weekColumns(shown.length, width, LABEL_ROOM) : null;
  const gap = weeks?.dense ? 'gap-0' : 'gap-2';
  const column = weeks === null ? '' : 'min-w-0 whitespace-nowrap';
  const labelled = (index: number) => weeks === null || weeks.labelled(index);
  // The newest label ends at the chart's edge instead of spilling over it.
  const side = (index: number) =>
    weeks?.compact && index === shown.length - 1 ? 'items-end' : 'items-center';
  const byQuarter =
    weeks?.compact === true &&
    new Set(shown.map((period) => period.quarter)).size > QUARTERS_NAMED_BY_DATE;
  const chart = (
    <div ref={ref}>
      <div
        data-testid={ids.qualityChart}
        role="img"
        aria-label={
          unit === 'week'
            ? 'Escaping bugs per week by severity'
            : 'Escaping bugs per period by severity'
        }
        className={`flex items-end border-b border-edge ${gap}`}
        style={{ height: PLOT + 24 }}
      >
        {shown.map((period, index) => {
          const q = period.quality;
          return (
            <div
              key={period.id}
              data-testid={ids.qualityChartBar}
              data-period-id={period.id}
              title={`${period.name}: ${q.escaping} escaping, ${q.foundBeforeRelease} found before release`}
              className={`flex flex-1 flex-col justify-end ${side(index)} ${column}`}
            >
              {labelled(index) && !weeks?.dense && (
                <b className="mb-1 text-[length:var(--text-xs)] tabular-nums">{q.escaping}</b>
              )}
              <div className="flex w-full max-w-10 flex-col-reverse">
                {SEVERITY_PARTS.map((part) => {
                  const n = severityCount(q.escapingBySeverity, part);
                  return n === 0 ? null : (
                    <span
                      key={part}
                      data-testid={ids.qualityChartSegment}
                      data-sev={part}
                      className={`block ${weeks?.dense ? '' : 'rounded-[2px] border-t border-panel'}`}
                      style={{ height: px(n), background: SEVERITY_FILLS[part] }}
                    />
                  );
                })}
                {q.foundBeforeRelease > 0 && (
                  <span
                    data-testid={ids.qualityChartSegment}
                    data-sev="foundBeforeRelease"
                    className={`box-border block ${
                      weeks?.dense ? '' : 'rounded-[2px] border border-dashed border-ink-muted'
                    }`}
                    style={{
                      height: px(q.foundBeforeRelease),
                      background: weeks?.dense ? FOUND_HATCH : undefined,
                    }}
                  />
                )}
              </div>
            </div>
          );
        })}
      </div>
      <div className={`flex pt-1 ${gap}`}>
        {shown.map((period, index) => (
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
                    : per100(period.quality.per100Prs)}
                </span>
              </>
            )}
          </div>
        ))}
      </div>
    </div>
  );
  return (
    <section className="rounded-md border border-edge bg-panel">
      <header className="flex flex-wrap items-baseline gap-2 border-b border-edge px-3 py-2">
        <h3 className="m-0 text-[length:var(--text-md)] font-semibold">Escaping bugs by {unit}</h3>
        <span className="text-[length:var(--text-sm)] text-ink-muted">
          small number: per 100 merged PRs
        </span>
        <span className="ml-auto">
          <QualityLegend hatched={weeks?.dense ?? false} />
        </span>
      </header>
      <div className="p-3">{chart}</div>
    </section>
  );
}

function QualityLegend({ hatched }: { hatched: boolean }) {
  return (
    <span className="flex flex-wrap items-center gap-3 text-[length:var(--text-xs)] text-ink-muted">
      {SEVERITY_PARTS.map((part) => (
        <span key={part} className="inline-flex items-center gap-1">
          <i
            aria-hidden="true"
            className="inline-block size-2.5 rounded-[2px]"
            style={{ background: SEVERITY_FILLS[part] }}
          />
          {SEVERITY_LABELS[part]}
        </span>
      ))}
      <span className="inline-flex items-center gap-1">
        <i
          aria-hidden="true"
          data-testid={ids.qualityLegendFound}
          className={`box-border inline-block size-2.5 rounded-[2px] ${
            hatched ? '' : 'border border-dashed border-ink-muted'
          }`}
          style={{ background: hatched ? FOUND_HATCH : undefined }}
        />
        Found before release
      </span>
    </span>
  );
}

import { useMemo } from 'react';
import { inspectionMetricsTestIds as ids } from '../testIds';
import type { LeadTimeChartProps } from './LeadTimeChartProps';
import { CHART_HEIGHT, leadTimeLayout, type ChartDot } from './chartGeometry';
import { useWidth } from './useWidth';

const TEXT = { fontSize: 10.5, fill: 'var(--color-muted)', fontFamily: 'var(--font-sans)' };
const VALUE = { ...TEXT, fill: 'var(--color-text)', fontWeight: 600 };
/** A halo so a label stays readable over bars and dots. */
const HALO = {
  paintOrder: 'stroke',
  stroke: 'var(--color-surface)',
  strokeWidth: 4,
  strokeLinejoin: 'round',
} as const;

const onActivate = (act: () => void) => (event: React.KeyboardEvent) => {
  if (event.key !== 'Enter' && event.key !== ' ') return;
  event.preventDefault();
  event.stopPropagation();
  act();
};

const dotTitle = (dot: ChartDot) =>
  `${dot.taskKey} ${dot.title} · ${dot.leadLabel}${dot.endedBy === 'resolved' ? ' (to Resolved)' : ''}`;

export function LeadTimeChart({
  periods,
  height = CHART_HEIGHT,
  unit = 'sprint',
  onPeriod,
  onDot,
}: LeadTimeChartProps) {
  const [ref, available] = useWidth();
  const weeks = unit === 'week';
  const layout = useMemo(
    () => leadTimeLayout(periods, available, height, weeks),
    [periods, available, height, weeks],
  );
  const counted = weeks && periods.length === 1 ? unit : `${unit}s`;

  // One outer div in both branches: useWidth observes it once, so it must survive a change between empty and periods.
  if (layout.empty) {
    return (
      <div ref={ref} className="min-w-0">
        <div
          data-testid={ids.chartEmpty}
          className="grid place-items-center text-[length:var(--text-sm)] text-ink-muted"
          style={{ height }}
        >
          No {unit}s in this range yet.
        </div>
      </div>
    );
  }

  const { width, top, left } = layout;
  return (
    <div ref={ref} className="min-w-0">
      <div data-testid={ids.chart}>
        <svg
          role="img"
          aria-label={`Mean lead time per ${unit} with one dot per task, over ${periods.length} ${counted}`}
          viewBox={`0 0 ${width} ${height}`}
          width="100%"
          height={height}
          style={{ display: 'block' }}
        >
          {layout.ticks.map((tick) => (
            <g key={tick.label}>
              <line
                x1={left}
                x2={width}
                y1={tick.y}
                y2={tick.y}
                style={{ stroke: 'var(--color-border)', strokeWidth: tick.base ? 1 : 0.6 }}
              />
              <text x={left - 6} y={tick.y + 3} textAnchor="end" style={TEXT}>
                {tick.label}
              </text>
            </g>
          ))}
          {layout.quarters.map((quarter) => (
            <g key={quarter.label}>
              {quarter.divider && (
                <line
                  x1={quarter.x - 4}
                  x2={quarter.x - 4}
                  y1={top - 6}
                  // Dense weeks have their names under other columns, where a divider would cross them.
                  y2={layout.dense ? layout.baseY : height - 4}
                  style={{ stroke: 'var(--color-muted)', strokeDasharray: '2 3' }}
                />
              )}
              {quarter.shown && (
                <text x={quarter.x} y={top - 2} style={TEXT}>
                  {quarter.label}
                </text>
              )}
            </g>
          ))}
          {layout.bars.map((bar) => (
            <g
              key={bar.periodId}
              data-testid={ids.chartBar}
              data-period-id={bar.periodId}
              data-in-progress={bar.inProgress || undefined}
              role="button"
              tabIndex={0}
              aria-label={`${bar.name}: mean ${bar.meanLabel ?? 'none'} over ${bar.tasks} tasks. Open the ${unit}.`}
              style={{ cursor: 'pointer' }}
              onClick={() => onPeriod(bar.periodId)}
              onKeyDown={onActivate(() => onPeriod(bar.periodId))}
            >
              <title>{`${bar.name}: mean ${bar.meanLabel ?? 'none'} over ${bar.tasks} tasks. Click to open.`}</title>
              <rect
                x={bar.hitX}
                y={top}
                width={bar.hitWidth}
                height={height - top - 4}
                style={{ fill: 'transparent' }}
              />
              {bar.top !== null && layout.dense && (
                <rect
                  x={bar.x}
                  y={bar.top}
                  width={bar.width}
                  height={bar.bottom - bar.top}
                  style={{
                    fill: 'color-mix(in srgb, var(--chart-completed) 55%, transparent)',
                    fillOpacity: bar.inProgress ? 0.4 : 1,
                  }}
                />
              )}
              {bar.top !== null && !layout.dense && (
                <>
                  <rect
                    x={bar.x}
                    y={bar.top}
                    width={bar.width}
                    height={bar.bottom - bar.top}
                    rx={3}
                    style={{
                      fill: bar.inProgress
                        ? 'none'
                        : 'color-mix(in srgb, var(--chart-completed) 30%, transparent)',
                      stroke: 'var(--chart-completed)',
                      strokeWidth: 1.2,
                      strokeDasharray: bar.inProgress ? '4 3' : undefined,
                    }}
                  />
                  <line
                    x1={bar.x - bar.cap}
                    x2={bar.x + bar.width + bar.cap}
                    y1={bar.top}
                    y2={bar.top}
                    style={{ stroke: 'var(--chart-completed)', strokeWidth: 2.4 }}
                  />
                </>
              )}
              {bar.labelled && (
                <>
                  <text
                    x={bar.labelX}
                    y={layout.periodLabelY}
                    textAnchor="middle"
                    style={{ ...VALUE, fontWeight: 500 }}
                  >
                    {bar.shortName}
                  </text>
                  {bar.inProgress && layout.compact ? (
                    // No room for the count beside it: the running week reads "so far", ending at the edge.
                    <text x={width} y={layout.tasksLabelY} textAnchor="end" style={TEXT}>
                      <tspan data-testid={ids.chartSoFar}>so far</tspan>
                    </text>
                  ) : (
                    <text x={bar.labelX} y={layout.tasksLabelY} textAnchor="middle" style={TEXT}>
                      {`${bar.tasks} task${bar.tasks === 1 ? '' : 's'}`}
                      {bar.inProgress && <tspan data-testid={ids.chartSoFar}> · so far</tspan>}
                    </text>
                  )}
                </>
              )}
            </g>
          ))}
          {layout.dots.map((dot) => (
            <circle
              key={dot.taskKey}
              data-testid={ids.chartDot}
              data-key={dot.taskKey}
              data-over={dot.over || undefined}
              role="button"
              // Years of weeks would be thousands of stops; a week's bar opens the table that lists its tasks.
              tabIndex={layout.dense ? -1 : 0}
              aria-label={dotTitle(dot)}
              cx={dot.cx}
              cy={dot.cy}
              r={dot.r}
              style={{
                cursor: 'pointer',
                fill: dot.over ? 'var(--color-danger)' : 'var(--color-text)',
                fillOpacity: dot.over ? 0.9 : 0.38,
              }}
              onClick={(event) => {
                event.stopPropagation();
                onDot(dot.taskKey);
              }}
              onKeyDown={onActivate(() => onDot(dot.taskKey))}
            >
              <title>{dotTitle(dot)}</title>
            </circle>
          ))}
          {layout.bars.map(
            (bar) =>
              bar.top !== null &&
              bar.labelled &&
              !layout.dense && (
                <text
                  key={bar.periodId}
                  x={bar.labelX}
                  y={bar.top - 6}
                  textAnchor="middle"
                  pointerEvents="none"
                  style={{ ...VALUE, ...HALO }}
                >
                  {bar.meanLabel}
                </text>
              ),
          )}
          {layout.dots
            .filter((dot) => dot.longest && !layout.compact)
            .map((dot) => (
              <text
                key={dot.taskKey}
                data-testid={ids.chartDotLabel}
                data-key={dot.taskKey}
                x={dot.cx + 6}
                y={dot.over ? top + 4 : dot.cy + 3}
                pointerEvents="none"
                style={{
                  ...TEXT,
                  ...HALO,
                  fill: dot.over ? 'var(--color-danger)' : 'var(--color-text)',
                  fontWeight: 600,
                }}
              >
                {`${dot.taskKey} ${dot.leadLabel}`}
              </text>
            ))}
        </svg>
      </div>
    </div>
  );
}

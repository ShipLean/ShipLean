import { Link } from 'react-router-dom';
import { Chip } from '../../components/Chip';
import { EstimateTotal, nothingEstimated } from '../../components/estimate/EstimateTotal';
import { estimateTestIds } from '../../components/estimate/testIds';
import { StateDot } from '../../components/StateDot';
import { TypeIcon } from '../../components/TypeIcon';
import type { FeatureBoardHeaderDto } from '@shiplean/core/api/views';
import { formatTokens } from '@shiplean/core/tokens';
import { routePath } from '../../routes';
import { SprintPill } from '../taskboard/rows/SprintPill';
import { sectionDomId, type FeatureBoardSectionLayout } from './featureBoardLayout';
import { featureBoardTestIds as ids } from './testIds';
import { useSprintsEnabled } from '../shell/useSprintsEnabled';

/** The Feature's identity and the roll-up for its tree, counted from the rows the board shows. */
export function FeatureBoardHeader({
  projectKey,
  header,
  sections,
}: {
  projectKey: string;
  header: FeatureBoardHeaderDto;
  /** The sections the board draws (none for a leaf Feature); each gets a jump chip. */
  sections: FeatureBoardSectionLayout[];
}) {
  const { tokens } = header;
  const sprintsOn = useSprintsEnabled();
  // Tokens left is not a share of work done, so a token project's bar counts closed tasks and sits
  // beside their count.
  const [done, total] =
    tokens != null
      ? [header.tasksClosed, header.tasksTotal]
      : [header.pointsClosed ?? 0, header.pointsTotal ?? 0];
  const percent = total === 0 ? 0 : Math.round((done / total) * 100);
  const bar = (
    <span
      data-testid={ids.pointsBar}
      data-percent={percent}
      className={`relative inline-block h-1.5 w-40 overflow-hidden rounded-[3px] bg-sunken touch:flex-1 ${tokens != null ? 'touch:min-w-16' : 'touch:min-w-0'}`}
    >
      <i className="absolute inset-y-0 left-0 bg-good" style={{ width: `${percent}%` }} />
    </span>
  );
  return (
    <section
      data-testid={ids.header}
      aria-label="Feature"
      className="grid gap-1.5 border-b border-edge bg-panel px-4 pt-2 pb-3"
    >
      <Link
        data-testid={ids.back}
        to={routePath('workItem', { key: projectKey, itemKey: header.key })}
        className="justify-self-start text-[length:var(--text-sm)] text-ink-muted no-underline hover:text-signal hover:underline touch:hidden"
      >
        ← {header.key} {header.title}
      </Link>
      <div className="flex flex-wrap items-center gap-2">
        <TypeIcon type="feature" />
        <span data-testid={ids.key} className="text-[length:var(--text-sm)]">
          {header.key}
        </span>
        <h1
          data-testid={ids.title}
          className="m-0 text-[length:var(--text-lg)] font-semibold touch:order-1 touch:basis-full"
        >
          {header.title}
        </h1>
        <span data-testid={ids.state}>
          <StateDot category={header.state.category} name={header.state.name} />
        </span>
        {header.featuresUnder > 0 ? (
          <span data-testid={ids.featuresUnder}>
            <Chip tone="accent">
              {header.featuresUnder} {header.featuresUnder === 1 ? 'Feature' : 'Features'} under it
            </Chip>
          </span>
        ) : null}
        <span className="flex-1 touch:hidden" />
        <span className="text-[length:var(--text-xs)] text-ink-muted touch:hidden">
          Feature board
        </span>
      </div>
      <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-[length:var(--text-sm)] text-ink-muted">
        <span data-testid={ids.stories}>
          <b className="text-ink">{header.storiesClosed}</b> of{' '}
          <b className="text-ink">{header.storiesTotal}</b> stories and bugs closed
        </span>
        <span className="inline-flex flex-wrap items-center gap-x-4 gap-y-1.5 touch:w-full">
          <span
            data-testid={ids.points}
            className={`inline-flex items-center gap-1.5 ${tokens != null ? 'touch:w-full' : 'touch:flex-1'}`}
          >
            {tokens != null ? null : bar}
            {tokens != null ? (
              <span>
                <span className="whitespace-nowrap">
                  <b className="text-ink">
                    <EstimateTotal tokens={tokens} show="total" />
                  </b>{' '}
                  {nothingEstimated(tokens) ? 'tokens' : 'tokens,'}
                </span>{' '}
                {nothingEstimated(tokens) ? null : (
                  <span className="whitespace-nowrap">
                    {/* The +n? is shown once, beside the estimate; the tooltip still says it. */}
                    <b
                      data-testid={estimateTestIds.total}
                      title={`${tokens.left.toLocaleString('en-US')} tokens${tokens.unestimated > 0 ? `, plus ${tokens.unestimated} unestimated` : ''}`}
                      className="tabular-nums text-ink"
                    >
                      {formatTokens(tokens.left)}
                    </b>{' '}
                    left
                  </span>
                )}
              </span>
            ) : (
              <span className="whitespace-nowrap">
                <b className="text-ink">{header.pointsClosed ?? 0}</b>/
                <b className="text-ink">{header.pointsTotal ?? 0}</b> pts
              </span>
            )}
          </span>
          <span
            data-testid={ids.tasks}
            className={`whitespace-nowrap ${tokens != null ? 'inline-flex items-center gap-1.5 touch:w-full' : ''}`}
          >
            {tokens != null ? bar : null}
            <span>
              Tasks <b className="text-ink">{header.tasksClosed}</b>/
              <b className="text-ink">{header.tasksTotal}</b>
            </span>
          </span>
        </span>
        {sprintsOn ? (
          <span
            data-testid={ids.sprints}
            className="inline-flex flex-wrap items-center gap-1 touch:w-full touch:[&>*]:min-h-[var(--touch-target)]"
          >
            {header.sprints.map((sprint) => (
              <SprintPill key={sprint.id} sprint={sprint} />
            ))}
            {header.anyInBacklog ? <SprintPill sprint={null} /> : null}
          </span>
        ) : null}
      </div>
      {sections.length > 0 ? (
        <div data-testid={ids.jump} className="flex flex-wrap items-center gap-1.5">
          <span className="text-[length:var(--text-xs)] text-ink-muted">Jump to</span>
          {sections.map(({ section }) => {
            const closed =
              section.storiesTotal === 0
                ? 0
                : Math.round((section.storiesClosed / section.storiesTotal) * 100);
            return (
              <button
                key={section.id}
                type="button"
                data-testid={ids.jumpChip}
                data-section={section.key}
                className="inline-flex h-6 touch:h-[var(--touch-target)] cursor-pointer items-center gap-1.5 rounded-full border border-edge bg-panel px-2 text-[length:var(--text-xs)] text-ink hover:border-signal"
                onClick={() =>
                  document
                    .getElementById(sectionDomId(section.id))
                    ?.scrollIntoView({ block: 'start' })
                }
              >
                <TypeIcon type="feature" />
                <span>{section.key}</span>
                {section.title}
                <span
                  data-testid={ids.jumpBar}
                  data-percent={closed}
                  className="relative inline-block h-1 w-[34px] overflow-hidden rounded-[2px] bg-sunken"
                >
                  <i
                    className="absolute inset-y-0 left-0 bg-good"
                    style={{ width: `${closed}%` }}
                  />
                </span>
              </button>
            );
          })}
        </div>
      ) : null}
    </section>
  );
}

import type { TokenTotalDto } from '@shiplean/core/api/estimates';
import type { SprintCapacityDto, SprintDto, SprintMetricsDto } from '@shiplean/core/api/sprints';
import { formatTokens } from '@shiplean/core/tokens';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { Link } from 'react-router-dom';
import { EstimateTotal, nothingEstimated } from '../../../components/estimate/EstimateTotal';
import { routePath } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import { sprintsTestIds as ids } from '../testIds';
import { KpiTile } from './KpiTile';
import { doneTaskCount, type SprintStory } from './sprintStories';

const ROW = 'flex flex-wrap items-stretch gap-3 touch:grid touch:grid-cols-4 touch:gap-1.5';

interface BacklogKpisProps {
  projectKey: string;
  sprint: SprintDto;
  metrics: SprintMetricsDto;
  capacity: SprintCapacityDto;
  /** What a sprint with no entered capacity plans against (the project's override, else the average). */
  velocity: number | undefined;
}

/** Committed against the team's capacity (or velocity when none is entered), completed, remaining and the days left. */
export function BacklogKpis({ projectKey, sprint, metrics, capacity, velocity }: BacklogKpisProps) {
  const { touch } = useTouchShell();
  const entered = capacity.members.length > 0;
  const planned = entered ? capacity.teamTotal : velocity;
  const capacityPath = routePath('capacity', { key: projectKey, sprintId: sprint.id });
  const committed = touch ? (
    // On a phone the whole tile is the link to Capacity (SHIP-724 D7).
    <KpiTile
      testId={ids.kpiCommitted}
      value={`${metrics.committed}`}
      unit={planned === undefined ? 'pts' : `/ ${planned}`}
      label={entered ? 'Committed' : 'Committed (vel.)'}
      to={capacityPath}
      linkTestId={ids.kpiCapacityEdit}
    />
  ) : (
    <KpiTile
      testId={ids.kpiCommitted}
      value={`${metrics.committed}`}
      unit={planned === undefined ? 'pts' : `/ ${planned} pts${entered ? '' : ' · velocity'}`}
      label={
        <>
          {entered ? 'Committed / team capacity' : 'Committed / velocity'} ·{' '}
          <Link data-testid={ids.kpiCapacityEdit} to={capacityPath}>
            edit
          </Link>
        </>
      }
    />
  );
  return (
    <div data-testid={ids.kpiRow} className={ROW}>
      {committed}
      <KpiTile
        testId={ids.kpiCompleted}
        value={`${metrics.completed}`}
        unit="pts"
        label="Completed"
      />
      <KpiTile
        testId={ids.kpiRemaining}
        value={`${metrics.remaining}`}
        unit="pts"
        label="Remaining"
      />
      <KpiTile testId={ids.kpiDaysLeft} value={sprint.timeLabel} label="Time left" wrap />
    </div>
  );
}

interface TokenKpisProps {
  sprint: SprintDto;
  /** The server's totals for the sprint. */
  tokens: TokenTotalDto;
  stories: SprintStory[];
  unparented: WorkItemDto[];
}

/** The same row in a project that estimates in tokens: estimated, left, tasks closed and the days left. No capacity. */
export function TokenKpis({ sprint, tokens, stories, unparented }: TokenKpisProps) {
  const { touch } = useTouchShell();
  // A phone's four tiles have no room for a unit beside the value: the k and m say tokens, and the label says closed tasks.
  const unit = touch ? undefined : 'tokens';
  const loose = unparented.filter((task) => task.state.category === 'completed').length;
  const closed = stories.reduce((count, entry) => count + doneTaskCount(entry), loose);
  const all = stories.reduce((count, entry) => count + entry.tasks.length, unparented.length);
  return (
    <div data-testid={ids.kpiRow} className={ROW}>
      <KpiTile
        testId={ids.kpiCommitted}
        value={
          // A phone's tile is too narrow for both on one line, so the +n? takes the line under the number.
          <span className="touch:[&>span]:whitespace-normal touch:[&>span>span]:block touch:[&>span>span]:text-xs">
            <EstimateTotal tokens={tokens} show="total" />
          </span>
        }
        unit={unit}
        // Tightened so that the whole word fits its tile at 320 px.
        label={<span className="touch:tracking-[-0.035em]">Estimated</span>}
      />
      <KpiTile
        testId={ids.kpiRemaining}
        value={
          nothingEstimated(tokens) ? (
            <EstimateTotal tokens={tokens} show="left" />
          ) : (
            formatTokens(tokens.left)
          )
        }
        unit={unit}
        label="Left"
      />
      <KpiTile
        testId={ids.kpiCompleted}
        value={touch ? `${closed}` : `${closed} / ${all}`}
        unit={touch ? `/ ${all}` : 'tasks'}
        label={touch ? 'Closed tasks' : 'Closed'}
        wrapLabel
      />
      <KpiTile testId={ids.kpiDaysLeft} value={sprint.timeLabel} label="Time left" wrap />
    </div>
  );
}

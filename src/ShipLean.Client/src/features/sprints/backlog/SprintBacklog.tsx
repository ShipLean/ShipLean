import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintCapacityDto, SprintDto } from '@shiplean/core/api/sprints';
import {
  useSprintBacklogRealtime,
  useSprintCapacity,
  useSprintItems,
  useSprintMetrics,
  useVelocity,
} from '../sprintsApi';
import { useTouchShell } from '../../../touch/useTouchShell';
import { sprintsTestIds as ids } from '../testIds';
import { BacklogKpis, TokenKpis } from './BacklogKpis';
import { BacklogTable } from './BacklogTable';
import { Burndown } from './Burndown';
import { GlanceRows } from './rail/GlanceRows';
import { PointsBar } from './rail/PointsByState';
import { railSummary } from './rail/railSummary';
import { SprintRail } from './rail/SprintRail';
import { sprintStories, unparentedTasks } from './sprintStories';

const FIGURES =
  'flex flex-wrap items-start justify-between gap-4 touch:grid touch:grid-cols-[minmax(0,1fr)] touch:gap-2.5';

/**
 * The Sprint backlog body: the figures and burndown, then the sprint's stories and bugs with their tasks. At 900px and below
 * (SHIP-724) it is one column: the figure tiles, the points bar, the burndown, the two glance rows (the rail's lists, each in
 * a sheet), then the list.
 *
 * A project that estimates in tokens has no capacity or velocity (SHIP-177): it is never asked for them, and shows the
 * sprint's totals with no burndown and no points.
 */
export function SprintBacklog(props: SprintProps) {
  return props.project.estimateUnit === 'tokens' ? (
    <BacklogBody {...props} />
  ) : (
    <PointsBacklog {...props} />
  );
}

interface SprintProps {
  project: ProjectDto;
  sprint: SprintDto;
}

/** What a sprint is planned against, which only a points project has. */
interface Plan {
  capacity: SprintCapacityDto | undefined;
  failed: boolean;
  velocity: number | undefined;
}

function PointsBacklog({ project, sprint }: SprintProps) {
  const capacity = useSprintCapacity(project.id, sprint.id);
  const velocity = useVelocity(project.id).data;
  const plan: Plan = {
    capacity: capacity.data,
    failed: capacity.isError,
    velocity: velocity === undefined ? undefined : (velocity.override ?? velocity.average),
  };
  return <BacklogBody project={project} sprint={sprint} plan={plan} />;
}

/** `plan` is left out in a token project. */
function BacklogBody({ project, sprint, plan }: SprintProps & { plan?: Plan }) {
  const { touch } = useTouchShell();
  const unit = plan ? 'points' : 'tokens';
  useSprintBacklogRealtime(project.id);
  const metrics = useSprintMetrics(project.id, sprint.id);
  const items = useSprintItems(project.id);
  const stories = items.data ? sprintStories(items.data, sprint.id) : undefined;
  const unparented = items.data ? unparentedTasks(items.data, sprint.id) : undefined;
  const summary = stories && unparented ? railSummary(stories, unparented, unit) : undefined;
  const failed = metrics.isError || plan?.failed || items.isError;
  return (
    <div data-testid={ids.backlog} className="flex items-start gap-4 p-4 touch:px-0 touch:py-3">
      <div className="grid min-w-0 flex-1 content-start gap-4 touch:grid-cols-[minmax(0,1fr)]">
        {failed ? (
          <p data-testid={ids.backlogLoadError} role="alert" className="m-0 text-alert">
            The sprint could not be loaded.
          </p>
        ) : null}
        {plan && metrics.data && plan.capacity ? (
          <div data-testid={ids.figures} className={FIGURES}>
            <BacklogKpis
              projectKey={project.key}
              sprint={sprint}
              metrics={metrics.data}
              capacity={plan.capacity}
              velocity={plan.velocity}
            />
            {touch && summary?.points ? <PointsBar points={summary.points} /> : null}
            <Burndown metrics={metrics.data} />
          </div>
        ) : null}
        {!plan && metrics.data?.tokens && stories && unparented ? (
          <div data-testid={ids.figures} className={FIGURES}>
            <TokenKpis
              sprint={sprint}
              tokens={metrics.data.tokens}
              stories={stories}
              unparented={unparented}
            />
          </div>
        ) : null}
        {touch && summary ? <GlanceRows projectId={project.id} summary={summary} /> : null}
        {stories && unparented ? (
          <div className="min-w-0">
            <BacklogTable
              projectId={project.id}
              sprintId={sprint.id}
              stories={stories}
              unparented={unparented}
              unit={unit}
            />
          </div>
        ) : null}
        {!failed && (!items.data || !metrics.data) ? (
          <p className="m-0 text-ink-muted">Loading…</p>
        ) : null}
      </div>
      {!touch && stories && unparented ? (
        <SprintRail projectId={project.id} stories={stories} unparented={unparented} unit={unit} />
      ) : null}
    </div>
  );
}

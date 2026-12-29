import type { ProjectDto } from '@shiplean/core/api/projects';
import projectFixture from '../../../../../../ShipLean.TestSupport/DtoFixtures/projects/project.json' with { type: 'json' };
import { RunPage } from '../../RunPage';

const project: ProjectDto = { ...projectFixture, role: 'member', estimateUnit: 'points' };

// The Run page as the route mounts it; the view state comes from the mounted route's query string.
export function RunPageHarness({ runId = 'sess-cc-1' }: { runId?: string }) {
  return <RunPage project={project} itemKey="SHIP-1" runId={runId} />;
}

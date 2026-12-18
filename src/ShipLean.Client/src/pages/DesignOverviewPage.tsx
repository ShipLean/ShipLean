import type { ProjectDto } from '@shiplean/core/api/projects';
import { DesignOverview } from '../features/design/overview/DesignOverview';
import { DesignSystemFrame } from '../features/design/system/DesignSystemFrame';
import { ReadAgainButton } from '../features/design/system/ReadAgainButton';
import { designTestIds } from '../features/design/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// Design › Overview: the tier and checks of the project's design system.
export function DesignOverviewPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.designOverview} testId={designTestIds.overviewPage} fill>
      {(project) => <DesignOverviewFrame project={project} />}
    </ProjectScreen>
  );
}

function DesignOverviewFrame({ project }: { project: ProjectDto }) {
  return (
    <DesignSystemFrame project={project} right={<ReadAgainButton projectId={project.id} />}>
      {(design) => <DesignOverview project={project} design={design} />}
    </DesignSystemFrame>
  );
}

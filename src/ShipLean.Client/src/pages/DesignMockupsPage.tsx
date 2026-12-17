import { isDesignDisabled } from '../features/design/designErrors';
import { useDesignMockups } from '../features/design/designQueries';
import { DesignOff } from '../features/design/DesignOff';
import { DesignMockupsList } from '../features/design/list/DesignMockupsList';
import { designTestIds } from '../features/design/testIds';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// Design › Mock-ups: every Feature of the project with marked files. With Design off the page is the message alone.
export function DesignMockupsPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.designMockups} testId={designTestIds.mockupsPage}>
      {(project) => <DesignMockupsBody project={project} />}
    </ProjectScreen>
  );
}

function DesignMockupsBody({ project }: { project: ProjectDto }) {
  const off = isDesignDisabled(useDesignMockups(project.id).error);
  return off ? <DesignOff /> : <DesignMockupsList project={project} />;
}

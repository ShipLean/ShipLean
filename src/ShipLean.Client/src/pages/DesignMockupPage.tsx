import { MockupViewer } from '../features/design/viewer/MockupViewer';
import { designTestIds } from '../features/design/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// One Feature's mock-ups in the viewer. The viewer shows the Design off message itself.
export function DesignMockupPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.designMockup} fill testId={designTestIds.mockupPage}>
      {(project) => <MockupViewer project={project} />}
    </ProjectScreen>
  );
}

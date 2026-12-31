import { pagesTestIds } from '../features/pages/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// One Feature's demo.
// TODO: replace the empty body with the screen.
export function FeatureDemoPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.featureDemo} testId={pagesTestIds.featureDemoPage}>
      {() => null}
    </ProjectScreen>
  );
}

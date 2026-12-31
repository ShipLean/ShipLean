import { pagesTestIds } from '../features/pages/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// The board of the work with no Feature.
// TODO: replace the empty body with the screen.
export function NoFeatureBoardPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.noFeatureBoard} testId={pagesTestIds.noFeatureBoardPage}>
      {() => null}
    </ProjectScreen>
  );
}

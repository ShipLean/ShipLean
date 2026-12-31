import { useParams } from 'react-router-dom';
import { FeatureDemoPanel } from '../features/featureDemo/FeatureDemoPanel';
import { pagesTestIds } from '../features/pages/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// One Feature's demo. An item that is not a Feature (or does not exist) shows the panel's failure state.
export function FeatureDemoPage() {
  const { itemKey = '' } = useParams();
  return (
    <ProjectScreen routeId={pageRouteIds.featureDemo} testId={pagesTestIds.featureDemoPage}>
      {(project) => <FeatureDemoPanel key={itemKey} project={project} itemKey={itemKey} />}
    </ProjectScreen>
  );
}

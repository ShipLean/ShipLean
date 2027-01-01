import { useSearchParams } from 'react-router-dom';
import { pagesTestIds } from '../features/pages/testIds';
import { NoFeatureBoardSettingsSlot } from '../slots/NoFeatureBoardSettingsSlot';
import { NoFeatureBoardSlot } from '../slots/NoFeatureBoardSlot';
import { noFeatureBoardSlots } from './noFeatureBoardSlots';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// The board of the work with no Feature.
export function NoFeatureBoardPage() {
  const [params, setParams] = useSearchParams();
  return (
    <ProjectScreen routeId={pageRouteIds.noFeatureBoard} testId={pagesTestIds.noFeatureBoardPage}>
      {(project) => {
        const slots = noFeatureBoardSlots(project, params, setParams);
        return (
          <>
            <NoFeatureBoardSlot {...slots.noFeatureBoard} />
            <NoFeatureBoardSettingsSlot {...slots.noFeatureBoardSettings} />
          </>
        );
      }}
    </ProjectScreen>
  );
}

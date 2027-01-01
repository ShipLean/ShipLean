import { useSearchParams } from 'react-router-dom';
import { findingsTestIds } from '../features/findings/testIds';
import { FindingsView } from '../features/findings/FindingsView';
import { findingsViewProps } from './findingsViewProps';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// Findings (SHIP-3260). The page owns the address; the view owns the read and what it shows. Its header band runs edge to
// edge under the top bar, so the screen's gutter is cancelled around it.
export function FindingsPage() {
  const [params, setParams] = useSearchParams();
  return (
    <ProjectScreen routeId={pageRouteIds.findings} testId={findingsTestIds.page}>
      {(project) => (
        <div className="-m-4">
          <FindingsView {...findingsViewProps(project, params, setParams)} />
        </div>
      )}
    </ProjectScreen>
  );
}
